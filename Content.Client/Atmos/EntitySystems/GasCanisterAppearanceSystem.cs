using Content.Client.Atmos.Components;
using Content.Shared.Atmos.Piping.Unary.Components;
using Content.Shared.SprayPainter.Prototypes;
using Robust.Client.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Client.Atmos.EntitySystems;

/// <summary>
/// Used to change the appearance of gas canisters.
/// </summary>
public sealed partial class GasCanisterAppearanceSystem : VisualizerSystem<GasCanisterComponent>
{
    [Dependency] private IPrototypeManager _prototypeManager = default!;

    protected override void OnAppearanceChange(EntityUid uid, GasCanisterComponent component, ref AppearanceChangeEvent args)
    {
        if (!AppearanceSystem.TryGetData<string>(uid, PaintableVisuals.Prototype, out var protoName, args.Component) || args.Sprite is not { } old)
            return;

        if (!_prototypeManager.HasIndex(protoName))
            return;

        // Create the given prototype and get its first layer.
        var tempUid = Spawn(protoName);
        SpriteSystem.LayerSetRsiState(uid, 0, SpriteSystem.LayerGetRsiState(tempUid, 0));

        // Starlight start
        // Keep the pressure integrity mask matched to canisters that have been spray painted.
        if (TryComp<MaxPressureVisualsComponent>(tempUid, out var paintedPressure)
            && TryComp<MaxPressureVisualsComponent>(uid, out var pressure)
            && paintedPressure.IntegrityMask is { } mask
            && SpriteSystem.LayerMapTryGet((uid, old), MaxPressureVisualLayers.Base, out var maskLayer, false))
        {
            pressure.IntegrityMask = mask;
            SpriteSystem.LayerSetRsiState((uid, old), maskLayer, mask);
        }
        // Starlight end

        QueueDel(tempUid);
    }
}
