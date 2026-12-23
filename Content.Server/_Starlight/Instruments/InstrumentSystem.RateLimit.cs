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

    private static readonly TimeSpan _notesOffInterval = TimeSpan.FromSeconds(0.5);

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
        if (_timing.RealTime < instrument.NextStartRejection)
            return;

        var delay = ControlRateLimitPeriod;
        instrument.NextStartRejection = _timing.RealTime + delay;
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
            if (!IsNoteOff(ev))
                continue;

            instrument.PendingNotesOff |= ev.Status == 0xFF ? ushort.MaxValue : (ushort) (1 << ev.Channel);
            instrument.PendingNotesOffTick = Math.Max(instrument.PendingNotesOffTick, ev.Tick);
        }
    }

    private static bool IsNoteOff(RobustMidiEvent ev)
        => ev.MidiCommand switch
        {
            RobustMidiCommand.NoteOff => true,
            RobustMidiCommand.NoteOn => ev.Velocity == 0,
            RobustMidiCommand.ControlChange => ev.Control is 120 or 123,
            RobustMidiCommand.SystemMessage => ev.Status == 0xFF || ev.Control == 0x0B,
            _ => false,
        };

    private void UpdateDeferred(EntityUid uid, InstrumentComponent instrument)
    {
        var now = _timing.RealTime;

        if (instrument.PendingNotesOff != 0 && now >= instrument.NextNotesOff)
        {
            var events = new List<RobustMidiEvent>(RobustMidiEvent.MaxChannels);
            for (byte i = 0; i < RobustMidiEvent.MaxChannels; i++)
            {
                if ((instrument.PendingNotesOff & (1 << i)) != 0)
                    events.Add(RobustMidiEvent.AllNotesOff(i, instrument.PendingNotesOffTick));
            }

            ClearNotesOff(instrument);
            instrument.NextNotesOff = now + _notesOffInterval;
            RaiseNetworkEvent(new InstrumentMidiEventEvent(GetNetEntity(uid), events.ToArray()));
        }

        if (instrument.PendingTracks is { } pending && now >= instrument.PendingTracksTime)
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
        instrument.PendingNotesOff = 0;
        instrument.PendingNotesOffTick = 0;
    }
}
