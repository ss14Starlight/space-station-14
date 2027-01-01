using Content.Shared._Starlight.Accessibility;
using Robust.Shared.Configuration;

namespace Content.Shared._Starlight.CCVar;

public sealed partial class StarlightCCVars
{
    /// <summary>
    /// Reduces amount of flashing and flickering effects in the game, such as explosions and other visual effects.
    /// </summary>
    public static readonly CVarDef<bool> ReducedFlashing =
        CVarDef.Create("accessibility.reduced_flashing", false, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Changes game color scheme to correct visuality for color blind people.
    /// </summary>
    public static readonly CVarDef<int> ColorblindFilter =
        CVarDef.Create("accessibility.colorblind_filter", (int) ColorblindFilterMode.Off, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// How strong filter applies.
    /// </summary>
    public static readonly CVarDef<float> ColorblindFilterStrength =
        CVarDef.Create("accessibility.colorblind_filter_strength", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// How much time popups should stay so you can read them.
    /// </summary>
    public static readonly CVarDef<float> TextDurationMultiplier =
        CVarDef.Create("accessibility.text_duration_multiplier", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);
}
