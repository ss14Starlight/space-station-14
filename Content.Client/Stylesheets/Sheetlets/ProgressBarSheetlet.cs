using Content.Client.Stylesheets.Colorspace;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client.Stylesheets.Sheetlets;

[CommonSheetlet]
public sealed class ProgressBarSheetlet : Sheetlet<PalettedStylesheet>
{
    public override StyleRule[] GetRules(PalettedStylesheet sheet, object config)
    {
        // TODO: 1) hardcoded colors, 2) yuck
        var progressBarBackground = new StyleBoxFlat
        {
            BackgroundColor = new Color(0.25f, 0.25f, 0.25f),
        };
        progressBarBackground.SetContentMarginOverride(StyleBox.Margin.Vertical, 14.5f);
        var progressBarForeground = new StyleBoxFlat
        {
            // Starlight start
            BackgroundColor = sheet.PositivePalette.ProgressFill
                ?? sheet.PositivePalette.Background.OkBlend(sheet.PositivePalette.Base, 0.15f),
            // Starlight end
        };
        progressBarForeground.SetContentMarginOverride(StyleBox.Margin.Vertical, 14.5f);

        return
        [
            E<ProgressBar>()
                .Prop(ProgressBar.StylePropertyBackground, progressBarBackground)
                .Prop(ProgressBar.StylePropertyForeground, progressBarForeground),
        ];
    }
}
