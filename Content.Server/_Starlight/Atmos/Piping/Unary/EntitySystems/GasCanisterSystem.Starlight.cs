using Content.Shared.Atmos;
using Content.Shared.Atmos.Piping.Binary.Components;
using Content.Shared.Atmos.Piping.Unary.Components;
using Content.Shared.NodeContainer;

// ReSharper disable once CheckNamespace
namespace Content.Server.Atmos.Piping.Unary.EntitySystems;

public sealed partial class GasCanisterSystem
{
    public void RefreshCanister(Entity<GasCanisterComponent> entity, NodeContainerComponent? nodes = null)
    {
        DirtyUI(entity, entity.Comp, nodes);
        var pressure = entity.Comp.Air.Pressure;
        entity.Comp.LastPressure = pressure;
        if (!TryComp<AppearanceComponent>(entity, out var appearance))
            return;

        var state = pressure switch
        {
            < 10 => 0,
            < Atmospherics.OneAtmosphere => 1,
            < 15 * Atmospherics.OneAtmosphere => 2,
            _ => 3,
        };
        _appearance.SetData(entity, GasCanisterVisuals.PressureState, state, appearance);
    }
}
