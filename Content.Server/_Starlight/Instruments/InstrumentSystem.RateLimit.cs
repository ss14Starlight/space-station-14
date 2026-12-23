using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.Instruments;
using Content.Shared.Instruments;
using Content.Shared.Players.RateLimiting;
using Robust.Shared.Audio.Midi;
using Robust.Shared.Enums;
using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Content.Server.Instruments;

public sealed partial class InstrumentSystem
{
    [Dependency] private SharedPlayerRateLimitManager _rateLimit = default!;

    private const string MidiBatchRateLimitKey = "MidiBatch";
    private const string MidiControlRateLimitKey = "MidiControl";
    private const string MidiTracksRateLimitKey = "MidiTracks";

    private const int MidiEventWindowTolerance = 2;

    private void InitializeRateLimits()
    {
        _rateLimit.Register(MidiBatchRateLimitKey,
            new RateLimitRegistration(StarlightCCVars.MidiBatchRateLimitPeriod,
                StarlightCCVars.MidiBatchRateLimitCount,
                null));

        _rateLimit.Register(MidiControlRateLimitKey,
            new RateLimitRegistration(StarlightCCVars.MidiControlRateLimitPeriod,
                StarlightCCVars.MidiControlRateLimitCount,
                null));

        _rateLimit.Register(MidiTracksRateLimitKey,
            new RateLimitRegistration(StarlightCCVars.MidiControlRateLimitPeriod,
                StarlightCCVars.MidiTracksRateLimitCount,
                null));
    }

    private bool IsRateLimited(ICommonSession session, string key)
        => _rateLimit.CountAction(session, key) != RateLimitStatus.Allowed;

    private static bool IsInstrumentPlayer(ICommonSession session, InstrumentComponent instrument)
        => session.AttachedEntity is { } attached && attached == instrument.InstrumentPlayer;

    private TimeSpan ControlRateLimitPeriod
        => TimeSpan.FromSeconds(_cfg.GetCVar(StarlightCCVars.MidiControlRateLimitPeriod));

    private void RejectStart(EntityUid uid, InstrumentComponent instrument, ICommonSession session)
    {
        var now = _timing.RealTime;
        if (instrument.LastStartRejection is { } last && last.Session == session && now < last.Until)
            return;

        var delay = ControlRateLimitPeriod;
        instrument.LastStartRejection = (session, now + delay);
        RaiseNetworkEvent(new InstrumentStartRejectedEvent(GetNetEntity(uid), delay), session);
    }

    private void DeferTracks(InstrumentComponent instrument, ICommonSession session, MidiTrack?[] tracks)
    {
        if (instrument.PendingTracks == null)
            instrument.PendingTracksTime = _timing.RealTime + ControlRateLimitPeriod;

        instrument.PendingTracks = (session, tracks);
    }

    private static void DeferNotesOff(InstrumentComponent instrument, RobustMidiEvent[] events)
    {
        foreach (var ev in events)
        {
            if (TryGetReleasedChannels(ev, out var channels))
            {
                for (var i = 0; i < RobustMidiEvent.MaxChannels; i++)
                {
                    if ((channels & (1 << i)) != 0 && instrument.HeldNotes[i] != UInt128.Zero)
                        instrument.PendingChannelsOff |= (ushort) (1 << i);
                }
            }
            else if (IsNoteOff(ev))
            {
                instrument.PendingNotesOff[ev.Channel] |= instrument.HeldNotes[ev.Channel] & KeyMask(ev.Key);
            }
            else
            {
                continue;
            }

            instrument.PendingNotesOffTick = Math.Max(instrument.PendingNotesOffTick, ev.Tick);
        }
    }

    private static InstrumentMidiEventEvent PrepareRelay(InstrumentComponent instrument, InstrumentMidiEventEvent msg, uint tick)
    {
        var pending = TakePendingNotesOff(instrument, tick);

        foreach (var ev in msg.MidiEvent)
        {
            if (TryGetReleasedChannels(ev, out var channels))
            {
                for (var i = 0; i < RobustMidiEvent.MaxChannels; i++)
                {
                    if ((channels & (1 << i)) != 0)
                        instrument.HeldNotes[i] = UInt128.Zero;
                }
            }
            else if (IsNoteOff(ev))
            {
                instrument.HeldNotes[ev.Channel] &= ~KeyMask(ev.Key);
            }
            else if (ev.MidiCommand == RobustMidiCommand.NoteOn)
            {
                instrument.HeldNotes[ev.Channel] |= KeyMask(ev.Key);
            }
        }

        return pending.Count == 0
            ? msg
            : new InstrumentMidiEventEvent(msg.Uid, [.. pending, .. msg.MidiEvent]);
    }

    private static List<RobustMidiEvent> TakePendingNotesOff(InstrumentComponent instrument, uint tick)
    {
        var events = new List<RobustMidiEvent>();

        if (tick > 0)
            tick--;

        for (byte channel = 0; channel < RobustMidiEvent.MaxChannels; channel++)
        {
            if ((instrument.PendingChannelsOff & (1 << channel)) != 0)
            {
                events.Add(RobustMidiEvent.AllNotesOff(channel, tick));
                instrument.HeldNotes[channel] = UInt128.Zero;
            }
            else if (instrument.PendingNotesOff[channel] is var pending && pending != UInt128.Zero)
            {
                for (byte key = 0; key < 128; key++)
                {
                    if ((pending & KeyMask(key)) != UInt128.Zero)
                        events.Add(RobustMidiEvent.NoteOff(channel, key, tick));
                }

                instrument.HeldNotes[channel] &= ~pending;
            }

            instrument.PendingNotesOff[channel] = UInt128.Zero;
        }

        instrument.PendingChannelsOff = 0;
        instrument.PendingNotesOffTick = 0;
        return events;
    }

    private static UInt128 KeyMask(byte key)
        => key < 128 ? UInt128.One << key : UInt128.Zero;

    private static bool IsNoteOff(RobustMidiEvent ev)
        => ev.MidiCommand == RobustMidiCommand.NoteOff
            || (ev.MidiCommand == RobustMidiCommand.NoteOn && ev.Velocity == 0);

    private static bool TryGetReleasedChannels(RobustMidiEvent ev, out ushort channels)
    {
        channels = ev.MidiCommand switch
        {
            RobustMidiCommand.SystemMessage when ev.Status == 0xFF && ev.Control == 0x0 => ushort.MaxValue,
            RobustMidiCommand.SystemMessage when ev.Control == 0x0B => (ushort) (1 << ev.Channel),
            RobustMidiCommand.ControlChange when ev.Control is 120 or 123 => (ushort) (1 << ev.Channel),
            _ => 0,
        };

        return channels != 0;
    }

    private void UpdateDeferred(EntityUid uid, InstrumentComponent instrument)
    {
        var notesOff = TakePendingNotesOff(instrument, instrument.PendingNotesOffTick);
        if (notesOff.Count > 0)
            RaiseNetworkEvent(new InstrumentMidiEventEvent(GetNetEntity(uid), notesOff.ToArray()));

        if (instrument.PendingTracks is { } pending && _timing.RealTime >= instrument.PendingTracksTime)
        {
            instrument.PendingTracks = null;

            if (pending.Session.Status != SessionStatus.Disconnected)
            {
                OnMidiSetChannels(new InstrumentSetChannelsEvent(GetNetEntity(uid), pending.Tracks),
                    new EntitySessionEventArgs(pending.Session));
            }
        }
    }

    private static void ClearNotesOff(InstrumentComponent instrument)
    {
        Array.Clear(instrument.HeldNotes);
        Array.Clear(instrument.PendingNotesOff);
        instrument.PendingChannelsOff = 0;
        instrument.PendingNotesOffTick = 0;
    }
}
