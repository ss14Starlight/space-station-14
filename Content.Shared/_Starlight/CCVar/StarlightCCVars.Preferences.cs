using Robust.Shared.Configuration;

namespace Content.Shared._Starlight.CCVar;

public sealed partial class StarlightCCVars
{
    public static readonly CVarDef<int> ConstructionFavoritesRateLimitCount =
        CVarDef.Create("preferences.construction_favorites_rate_limit_count", 30, CVar.SERVERONLY);

    public static readonly CVarDef<float> ConstructionFavoritesRateLimitPeriod =
        CVarDef.Create("preferences.construction_favorites_rate_limit_period", 10f, CVar.SERVERONLY);
}
