using Robust.Shared.Configuration;

namespace Content.Shared._Starlight.CCVar;

public sealed partial class StarlightCCVars
{
    /// <summary>
    /// Number of times a player may request the guidebook data per <see cref="GuidebookDataRateLimitPeriod"/>.
    /// </summary>
    public static readonly CVarDef<int> GuidebookDataRateLimitCount =
        CVarDef.Create("guidebook.data_rate_limit_count", 5, CVar.SERVERONLY);

    /// <summary>
    /// Period, in seconds, over which guidebook data requests are counted.
    /// </summary>
    public static readonly CVarDef<float> GuidebookDataRateLimitPeriod =
        CVarDef.Create("guidebook.data_rate_limit_period", 30f, CVar.SERVERONLY);
}
