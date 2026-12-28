using Content.Shared._Starlight.FireDragon;
using Robust.Client.Graphics;
using Robust.Shared.Enums;

namespace Content.Client._Starlight.FireDragon;

/// <summary>
/// Draws the Predator Hunt warning at the edges of the affected player's viewport.
/// </summary>
public sealed class PredatorHuntOverlay : Robust.Client.Graphics.Overlay
{
    public override OverlaySpace Space => OverlaySpace.ScreenSpace;
    public PredatorHuntStatusEffectComponent? Effect;

    /// <inheritdoc/>
    protected override void Draw(in OverlayDrawArgs args)
    {
        if (Effect is not { } effect)
            return;

        var bounds = args.ViewportBounds;
        var screen = args.ScreenHandle;

        // A subtle ember-colored border leaves the center of the screen clear.
        for (var band = 0; band < effect.OverlayBands; band++)
        {
            var thickness = (effect.OverlayBands - band) * bounds.Height * effect.OverlayBandThickness;
            var innerTop = bounds.Top + thickness;
            var innerBottom = bounds.Bottom - thickness;
            var color = effect.OverlayColor;
            screen.DrawRect(new UIBox2(bounds.Left, bounds.Top, bounds.Right, innerTop), color);
            screen.DrawRect(new UIBox2(bounds.Left, innerBottom, bounds.Right, bounds.Bottom), color);
            screen.DrawRect(new UIBox2(bounds.Left, innerTop, bounds.Left + thickness, innerBottom), color);
            screen.DrawRect(new UIBox2(bounds.Right - thickness, innerTop, bounds.Right, innerBottom), color);
        }
    }
}
