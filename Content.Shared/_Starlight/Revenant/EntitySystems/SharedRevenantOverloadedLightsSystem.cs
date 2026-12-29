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
namespace Content.Shared.Revenant.EntitySystems;

public abstract partial class SharedRevenantOverloadedLightsSystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ESSparksSystem _sparks = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    /// <summary>
    /// Makes all visible nearby lights become overloaded and zap humanoids.
    /// </summary>
    public void OverloadNearbyLights(Entity<RevenantComponent?> revenant)
    {
        if (!Resolve(revenant.Owner, ref revenant.Comp))
            return;

        var lights = _lookup.GetEntitiesInRange<PoweredLightComponent>(
            Transform(revenant).Coordinates,
            revenant.Comp.OverloadRadius,
            LookupFlags.Uncontained);

        foreach (var light in lights)
        {
            if (CanSeeLight(revenant, light))
                TryOverload(light.AsNullable(), revenant.Owner, revenant.Comp.OverloadZapRadius);
        }
    }

    /// <summary>
    /// Makes a lit light flare up and zap everyone near it after a delay.
    /// </summary>
    public bool TryOverload(Entity<PoweredLightComponent?> light, EntityUid revenant, float zapRange)
    {
        if (!Resolve(light.Owner, ref light.Comp) || !light.Comp.CurrentLit || HasComp<RevenantOverloadedLightsComponent>(light))
            return false;

        var overloaded = AddComp<RevenantOverloadedLightsComponent>(light);
        overloaded.Revenant = revenant;
        overloaded.ZapRange = zapRange;

        _popup.PopupEntity(Loc.GetString("revenant-overload-light-flare", ("light", light.Owner)), light, PopupType.MediumCaution);
        _sparks.DoSparks(light, cooldown: false);
        return true;
    }

    /// <summary>
    /// Returns true if entity can see that light(there's no objects on path or occluded).
    /// </summary>
    public bool CanSeeLight(EntityUid uid, EntityUid light)
        => _interaction.InRangeUnobstructed(
            uid,
            light,
            0f,
            CollisionGroup.Opaque,
            e => !TryComp<OccluderComponent>(e, out var occluder) || !occluder.Enabled);

    protected List<EntityUid> GetZapTargets(Entity<RevenantOverloadedLightsComponent> light)
    {
        var targets = new List<EntityUid>();

        if (!TryComp<PoweredLightComponent>(light, out var powered) || !powered.CurrentLit)
            return targets;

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

            targets.Add(mob);
        }

        return targets;
    }
}
