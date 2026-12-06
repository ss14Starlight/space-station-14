using Robust.Shared.Configuration;

namespace Content.Shared._Starlight.CCVar;

public sealed partial class StarlightCCVars
{
    /// <summary>
    /// Graphics preset in use, a <see cref="GraphicsQualityLevel"/>.
    /// <see cref="GraphicsQualityLevel.Custom"/> means the player set options by himself.
    /// </summary>
    public static readonly CVarDef<int> GraphicsQuality =
        CVarDef.Create("graphics.quality", (int) GraphicsQualityLevel.High, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Whether the client picks the graphics preset by itself and lowers it when the frame rate stays low in game.
    /// </summary>
    public static readonly CVarDef<bool> GraphicsQualityAuto =
        CVarDef.Create("graphics.quality_auto", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Set once the first automatic pick has run. Clear it to run the pick again on the next start.
    /// </summary>
    public static readonly CVarDef<bool> GraphicsQualityDetected =
        CVarDef.Create("graphics.quality_detected", false, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Automatic preset steps down while the average frame rate in game stays under this.
    /// </summary>
    public static readonly CVarDef<int> GraphicsQualityAutoMinFps =
        CVarDef.Create("graphics.quality_auto_min_fps", 40, CVar.CLIENTONLY | CVar.ARCHIVE);
}

/// <summary>
/// Graphics presets, from the cheapest to the most expensive.
/// </summary>
public enum GraphicsQualityLevel
{
    Low = 0,
    Medium = 1,
    High = 2,
    Ultra = 3,
    Custom = 4,
}
