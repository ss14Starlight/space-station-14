using Content.Shared._Starlight.Mechs;
using Content.Shared._Starlight.Mechs.Components;
using Robust.Client.GameObjects;

namespace Content.Client._Starlight.Mechs;

public sealed partial class MechAssemblyVisualizerSystem : VisualizerSystem<MechAssemblyVisualsComponent>
{
    protected override void OnAppearanceChange(EntityUid uid, MechAssemblyVisualsComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null ||
            !AppearanceSystem.TryGetData<int>(uid, MechAssemblyVisuals.State, out var state, args.Component))
            return;

        SpriteSystem.LayerSetRsiState((uid, args.Sprite), 0, $"{component.StatePrefix}{state}");
    }
}
