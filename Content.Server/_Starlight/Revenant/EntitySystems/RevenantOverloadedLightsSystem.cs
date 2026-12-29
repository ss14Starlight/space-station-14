using Content.Server.Electrocution;
using Content.Shared._ES.Sparks;
using Content.Shared.Revenant.Components;

// ReSharper disable once CheckNamespace
namespace Content.Server.Revenant.EntitySystems;

public sealed partial class RevenantOverloadedLightsSystem
{
    [Dependency] private ElectrocutionSystem _electrocution = default!;
    [Dependency] private ESSparksSystem _sparks = default!;

    private void ZapNearbyMobs(Entity<RevenantOverloadedLightsComponent> light)
    {
        foreach (var mob in GetZapTargets(light))
        {
            _beam.TryCreateBeam(light, mob, light.Comp.ZapBeamEntityId);
            _electrocution.TryDoElectrocution(mob, light, light.Comp.ZapDamage, light.Comp.ZapStun, true, ignoreInsulation: true);
            _sparks.DoSparks(mob, cooldown: false);
        }
    }
}
