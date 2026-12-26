using Content.Server.Electrocution;
using Content.Shared._ES.Sparks;
using Content.Shared._Starlight.NullSpace.Components;
using Content.Shared.Interaction;
using Content.Shared.Light.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Revenant.Components;

// ReSharper disable once CheckNamespace
namespace Content.Server.Revenant.EntitySystems;

public sealed partial class RevenantOverloadedLightsSystem
{
    [Dependency] private ElectrocutionSystem _electrocution = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ESSparksSystem _sparks = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    /// <summary>
    /// Makes a lit light flare up and zap everyone near it after a delay.
    /// </summary>
    public bool TryOverload(Entity<PoweredLightComponent> light, EntityUid revenant, float zapRange)
    {
        if (!light.Comp.CurrentLit || HasComp<RevenantOverloadedLightsComponent>(light))
            return false;

        var overloaded = AddComp<RevenantOverloadedLightsComponent>(light);
        overloaded.Revenant = revenant;
        overloaded.ZapRange = zapRange;

        _popup.PopupEntity(Loc.GetString("revenant-overload-light-flare", ("light", light.Owner)), light, PopupType.MediumCaution);
        _sparks.DoSparks(light, cooldown: false);
        return true;
    }

    public bool CanSeeLight(EntityUid uid, EntityUid light)
        => _interaction.InRangeUnobstructed(
            uid,
            light,
            0f,
            CollisionGroup.Opaque,
            e => !TryComp<OccluderComponent>(e, out var occluder) || !occluder.Enabled);

    private void ZapNearbyMobs(Entity<RevenantOverloadedLightsComponent> light)
    {
        if (!TryComp<PoweredLightComponent>(light, out var powered) || !powered.CurrentLit)
            return;

        var mobs = _lookup.GetEntitiesInRange<MobStateComponent>(
            Transform(light).Coordinates,
            light.Comp.ZapRange,
            LookupFlags.Uncontained);

        foreach (var mob in mobs)
        {
            if (mob.Owner == light.Comp.Revenant
                || _mobState.IsDead(mob, mob.Comp)
                || HasComp<NullSpaceComponent>(mob)
                || !CanSeeLight(mob, light))
                continue;

            _beam.TryCreateBeam(light, mob, light.Comp.ZapBeamEntityId);
            _electrocution.TryDoElectrocution(mob, light, light.Comp.ZapDamage, light.Comp.ZapStun, true, ignoreInsulation: true);
            _sparks.DoSparks(mob, cooldown: false);
        }
    }
}
