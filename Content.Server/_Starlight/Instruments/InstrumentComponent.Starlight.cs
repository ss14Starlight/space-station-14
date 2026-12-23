using Content.Shared.Instruments;
using Robust.Shared.Audio.Midi;
using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Content.Server.Instruments;

// All times here are in real time, like the rate limits themselves.
public sealed partial class InstrumentComponent
{
    /// <summary>
    /// Notes that listeners are currently holding, as a bitmask of keys for each channel.
    /// </summary>
    public readonly UInt128[] HeldNotes = new UInt128[RobustMidiEvent.MaxChannels];

    public readonly UInt128[] PendingNotesOff = new UInt128[RobustMidiEvent.MaxChannels];

    [ViewVariables] public ushort PendingChannelsOff;
    [ViewVariables] public uint PendingNotesOffTick;

    /// <summary>
    /// Latest track metadata that was rate limited, applied at <see cref="PendingTracksTime"/>.
    /// </summary>
    public (ICommonSession Session, MidiTrack?[] Tracks)? PendingTracks;
    [ViewVariables] public TimeSpan PendingTracksTime;

    public (ICommonSession Session, TimeSpan Until)? LastStartRejection;
}
