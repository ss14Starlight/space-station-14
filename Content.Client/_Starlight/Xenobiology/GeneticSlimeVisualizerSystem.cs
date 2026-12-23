using Content.Shared._Starlight.Xenobiology.Genetics;
using Robust.Client.GameObjects;

namespace Content.Client._Starlight.Xenobiology;

/// <summary>
/// Colors a genetic slime's body layer from the genome color in its appearance data.
/// </summary>
public sealed class GeneticSlimeVisualizerSystem : VisualizerSystem<GeneticSlimeComponent>
{
    protected override void OnAppearanceChange(EntityUid uid, GeneticSlimeComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite is not { } sprite)
            return;

        if (!AppearanceSystem.TryGetData<Color>(uid, GeneticSlimeVisuals.Color, out var color, args.Component))
            return;

        if (!SpriteSystem.LayerMapTryGet((uid, sprite), GeneticSlimeVisualLayers.Body, out var layer, false))
            return;

        SpriteSystem.LayerSetColor((uid, sprite), layer, color);
    }
}
