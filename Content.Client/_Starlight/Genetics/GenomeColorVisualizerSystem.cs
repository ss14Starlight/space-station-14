using Content.Shared._Starlight.Genetics;
using Content.Shared._Starlight.Genetics.Components;
using Robust.Client.GameObjects;

namespace Content.Client._Starlight.Genetics;

/// <summary>
/// Colors the <see cref="GenomeColorLayers.Body"/> layer from the genome color in the entity's appearance data.
/// </summary>
public sealed class GenomeColorVisualizerSystem : VisualizerSystem<GenomeColorComponent>
{
    protected override void OnAppearanceChange(EntityUid uid, GenomeColorComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite is not { } sprite)
            return;

        if (!AppearanceSystem.TryGetData<Color>(uid, GenomeColorVisuals.Color, out var color, args.Component))
            return;

        if (!SpriteSystem.LayerMapTryGet((uid, sprite), GenomeColorLayers.Body, out var layer, false))
            return;

        SpriteSystem.LayerSetColor((uid, sprite), layer, color);
    }
}
