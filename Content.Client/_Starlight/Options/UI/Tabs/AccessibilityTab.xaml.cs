using Content.Shared._Starlight.Accessibility;
using Content.Shared._Starlight.CCVar;

// ReSharper disable once CheckNamespace
namespace Content.Client.Options.UI.Tabs;

public sealed partial class AccessibilityTab
{
    private const float MaxTextDuration = 3f;

    private void InitializeStarlight()
    {
        Control.AddOptionCheckBox(StarlightCCVars.ReducedFlashing, ReducedFlashingCheckBox);
        Control.AddOptionCheckBox(StarlightCCVars.ChatHighlightPing, HighlightPingCheckBox);
        Control.AddOptionDropDown(StarlightCCVars.ColorblindFilter, ColorblindFilterDropDown,
        [
            new((int) ColorblindFilterMode.Off, Loc.GetString("ui-options-colorblind-filter-off")),
            new((int) ColorblindFilterMode.Protanopia, Loc.GetString("ui-options-colorblind-filter-protanopia")),
            new((int) ColorblindFilterMode.Deuteranopia, Loc.GetString("ui-options-colorblind-filter-deuteranopia")),
            new((int) ColorblindFilterMode.Tritanopia, Loc.GetString("ui-options-colorblind-filter-tritanopia")),
        ]);
        Control.AddOptionPercentSlider(StarlightCCVars.ColorblindFilterStrength, ColorblindFilterStrengthSlider);
        Control.AddOptionPercentSlider(StarlightCCVars.TextDurationMultiplier, TextDurationSlider, 1f, MaxTextDuration);
    }
}
