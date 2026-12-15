using Content.Shared._Starlight.CosmicCult.Components;
using Content.Shared._Starlight.CosmicCult.Components.Examine;
using Content.Shared._Starlight.NullSpace.Components;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Mind.Components;
using Content.Shared.NPC;

namespace Content.Shared._Starlight.CosmicCult;

public abstract partial class SharedCosmicCultSystem
{
    private void OnCosmicBlank(Entity<CosmicCultComponent> uid, ref EventCosmicBlank args)
    {
        if (!TryComp<MindContainerComponent>(args.Target, out var mindContainer) || !mindContainer.HasMind)
        {
            if (_net.IsServer)
                _popup.PopupEntity(Loc.GetString("cosmicability-generic-fail"), uid, uid);
            return;
        }

        if (EntityIsCultist(args.Target)
            || HasComp<CosmicBlankComponent>(args.Target)
            || (HasComp<ActiveNPCComponent>(args.Target) && !IsConvertible(args.Target))
            || !_mobState.IsAlive(args.Target)
            || (IsConvertible(args.Target) && !HasPredictedMind(args.Target))
            || (!HasComp<HumanoidAppearanceComponent>(args.Target) && !IsConvertible(args.Target)))
        {
            if (_net.IsServer)
                _popup.PopupEntity(Loc.GetString("cosmicability-generic-fail"), uid, uid);
            return;
        }

        foreach (var entity in _lookup.GetEntitiesIntersecting(Transform(uid).Coordinates))
            if (HasComp<NullSpaceBlockerComponent>(entity))
            {
                if (_net.IsServer)
                    _popup.PopupEntity(Loc.GetString("cosmicability-generic-fail"), uid, uid);
                return;
            }

        if (args.Handled)
            return;

        // Target is in Nullspace? Shunt it!
        if (HasComp<NullSpaceComponent>(args.Target))
            ShuntFromNullSpace(args.Target);

        var delay = uid.Comp.CosmicEmpowered
            ? CosmicCultComponent.EmpoweredCosmicBlankDelay
            : CosmicCultComponent.DefaultCosmicBlankDelay;
        var doargs = new DoAfterArgs(EntityManager, uid, delay, new EventCosmicBlankDoAfter(), uid, args.Target)
        {
            DistanceThreshold = 1.5f,
            Hidden = false,
            BreakOnDamage = true,
            BreakOnMove = true,
            BreakOnDropItem = true,
        };
        args.Handled = true;
        _doAfter.TryStartDoAfter(doargs);
        if (_net.IsServer)
            _popup.PopupEntity(Loc.GetString("cosmicability-blank-begin", ("target", Identity.Entity(uid, EntityManager))), uid, args.Target);
    }
}
