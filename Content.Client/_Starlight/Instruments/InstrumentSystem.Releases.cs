using Robust.Shared.Audio.Midi;

// ReSharper disable once CheckNamespace
namespace Content.Client.Instruments;

public sealed partial class InstrumentSystem
{
    private static uint CountLeadingReleases(IReadOnlyList<RobustMidiEvent> events)
    {
        var count = 0;
        var lastTick = uint.MinValue;

        for (var i = 0; i < events.Count && IsRelease(events[i]); i++)
        {
            lastTick = Math.Max(lastTick, events[i].Tick);

            if (i + 1 == events.Count || events[i + 1].Tick > lastTick)
                count = i + 1;
        }

        return (uint) count;
    }

    private static bool IsRelease(RobustMidiEvent ev)
        => ev.MidiCommand switch
        {
            RobustMidiCommand.NoteOff => true,
            RobustMidiCommand.NoteOn => ev.Velocity == 0,
            RobustMidiCommand.SystemMessage => ev.Status != 0xFF && ev.Control == 0x0B,
            _ => false,
        };
}
