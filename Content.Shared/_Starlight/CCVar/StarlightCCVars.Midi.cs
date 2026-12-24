using Robust.Shared.Configuration;

namespace Content.Shared._Starlight.CCVar;

public sealed partial class StarlightCCVars
{
    /// <summary>
    /// Max amount of batches player can sent per period.
    /// </summary>
    public static readonly CVarDef<int> MidiBatchRateLimitCount =
        CVarDef.Create("midi.batch_rate_limit_count", 240, CVar.SERVERONLY);

    /// <summary>
    /// Period for <seealso cref="MidiBatchRateLimitCount"/>. 1 means 1 second, 60 means 1 minute, etc.
    /// </summary>
    public static readonly CVarDef<float> MidiBatchRateLimitPeriod =
        CVarDef.Create("midi.batch_rate_limit_period", 1f, CVar.SERVERONLY);

    /// <summary>
    /// Instrument control changes (start, band master, channel filters) player may make per period.
    /// </summary>
    public static readonly CVarDef<int> MidiControlRateLimitCount =
        CVarDef.Create("midi.control_rate_limit_count", 200, CVar.SERVERONLY);

    /// <summary>
    /// Track name updates player may send per period. Each one is written to the admin logs.
    /// </summary>
    public static readonly CVarDef<int> MidiTracksRateLimitCount =
        CVarDef.Create("midi.tracks_rate_limit_count", 10, CVar.SERVERONLY);

    public static readonly CVarDef<float> MidiControlRateLimitPeriod =
        CVarDef.Create("midi.control_rate_limit_period", 5f, CVar.SERVERONLY);
}
