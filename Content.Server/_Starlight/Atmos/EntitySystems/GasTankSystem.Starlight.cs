using Content.Shared.Atmos.Components;
using Content.Shared.Body.Organ;

// ReSharper disable once CheckNamespace
namespace Content.Server.Atmos.EntitySystems;

public sealed partial class GasTankSystem
{
    /// <summary>Keep held tank readouts and predicted gas usage in sync with the mixture.</summary>
    public void RefreshTank(Entity<GasTankComponent> tank)
    {
        var air = tank.Comp.Air;
        if (tank.Comp.TotalMoles != air.TotalMoles)
        {
            tank.Comp.TotalMoles = air.TotalMoles;
            DirtyField(tank.Owner, tank.Comp, nameof(GasTankComponent.TotalMoles));
        }

        if (tank.Comp.TankPressure == air.Pressure)
            return;

        tank.Comp.TankPressure = air.Pressure;
        DirtyField(tank.Owner, tank.Comp, nameof(GasTankComponent.TankPressure));

        if (UI.IsUiOpen(tank.Owner, SharedGasTankUiKey.Key) || UI.IsUiOpen(tank.Owner, SharedGasTankUiKey.OrganKey))
            UpdateUserInterface(tank);
    }

    protected override void OnGasTankEmptyOrgan(Entity<GasTankComponent> ent, ref GasTankEmptyOrganMessage args)
    {
        if (!TryComp<OrganComponent>(ent, out var organ) || ent.Comp.Air.TotalMoles <= 0)
            return;

        var environment = _atmosphereSystem.GetContainingMixture(ent.Owner, false, true);
        if (environment != null)
            _atmosphereSystem.Merge(environment, ent.Comp.Air);

        ent.Comp.Air.Clear();
        RefreshTank(ent);
        Audio.PlayPvs(ent.Comp.RuptureSound, organ.Body ?? ent.Owner);
    }
}
