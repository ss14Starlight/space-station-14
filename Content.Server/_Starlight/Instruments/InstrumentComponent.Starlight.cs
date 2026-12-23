using Content.Shared.Instruments;
using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Content.Server.Instruments;

// All times here are in real time, like the rate limits themselves.
public sealed partial class InstrumentComponent
{
    /// <summary>
    /// Bitmask of channels whose note-offs were in a batch that was not relayed.
    /// </summary>
    [ViewVariables] public ushort PendingNotesOff;
    [ViewVariables] public uint PendingNotesOffTick;
    [ViewVariables] public TimeSpan NextNotesOff;

    /// <summary>
    /// Latest track metadata that was rate limited, applied at <see cref="PendingTracksTime"/>.
    /// </summary>
    public (ICommonSession Session, MidiTrack?[] Tracks)? PendingTracks;
    [ViewVariables] public TimeSpan PendingTracksTime;

    [ViewVariables] public TimeSpan NextStartRejection;
}
