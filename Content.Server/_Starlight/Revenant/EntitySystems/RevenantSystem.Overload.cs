using Content.Shared.Light.Components;
using Content.Shared.Revenant.Components;

// ReSharper disable once CheckNamespace
namespace Content.Server.Revenant.EntitySystems;

public sealed partial class RevenantSystem
{
    [Dependency] private RevenantOverloadedLightsSystem _overloadedLights = default!;

    private void OverloadNearbyLights(Entity<RevenantComponent> ent)
    {
        var lights = _lookup.GetEntitiesInRange<PoweredLightComponent>(
            Transform(ent).Coordinates,
            ent.Comp.OverloadRadius,
            LookupFlags.Uncontained);

        foreach (var light in lights)
        {
            if (_overloadedLights.CanSeeLight(ent, light))
                _overloadedLights.TryOverload(light, ent.Owner, ent.Comp.OverloadZapRadius);
        }
    }
}
