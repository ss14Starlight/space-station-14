using Robust.Shared.Configuration;

namespace Content.Shared._Starlight.CCVar;

public sealed partial class StarlightCCVars
{
    /// <summary>
    /// Maximum construction-favorite update requests allowed per rate-limit period.
    /// </summary>
    public static readonly CVarDef<int> ConstructionFavoritesRateLimitCount =
        CVarDef.Create("preferences.construction_favorites_rate_limit_count", 30, CVar.SERVERONLY);

    /// <summary>
    /// Period used to rate-limit construction-favorite updates.
    /// </summary>
    public static readonly CVarDef<float> ConstructionFavoritesRateLimitPeriod =
        CVarDef.Create("preferences.construction_favorites_rate_limit_period", 10f, CVar.SERVERONLY);
}
