using Content.Shared._Starlight.CosmicCult.Components;
using Content.Shared._Starlight.NullSpace.Components;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.NPC;
using Content.Shared.SSDIndicator;

namespace Content.Shared._Starlight.CosmicCult;

public abstract partial class SharedCosmicCultSystem
{
    private void OnCosmicSiphon(Entity<CosmicCultComponent> uid, ref EventCosmicSiphon args)
    {
        if (args.Handled)
            return;

        foreach (var entity in _lookup.GetEntitiesIntersecting(Transform(uid).Coordinates))
            if (HasComp<NullSpaceBlockerComponent>(entity))
            {
                if (_net.IsServer)
                    _popup.PopupEntity(Loc.GetString("cosmicability-generic-fail"), uid, uid);
                return;
            }
        if (uid.Comp.EntropyStored >= uid.Comp.EntropyStoredCap)
        {
            if (_net.IsServer)
                _popup.PopupEntity(Loc.GetString("cosmicability-siphon-full"), uid, uid);
            return;
        }
        if (TryComp<SSDIndicatorComponent>(args.Target, out var ssdComp) && ssdComp.IsSSD)
        {
            if (_net.IsServer)
                _popup.PopupEntity(Loc.GetString("cosmicability-siphon-fail-ssd", ("target", Identity.Entity(args.Target, EntityManager))), uid, uid);
            return;
        }
        if ((HasComp<ActiveNPCComponent>(args.Target) && !IsConvertible(args.Target))
            || HasComp<CosmicCultComponent>(args.Target)
            || !_mobState.IsAlive(args.Target)
            || (IsConvertible(args.Target) && !_mind.TryGetMind(args.Target, out _, out _))
            || (!HasComp<HumanoidAppearanceComponent>(args.Target) && !IsConvertible(args.Target)))
        {
            if (_net.IsServer)
                _popup.PopupEntity(Loc.GetString("cosmicability-siphon-fail", ("target", Identity.Entity(args.Target, EntityManager))), uid, uid);
            return;
        }

        var doargs = new DoAfterArgs(EntityManager, uid, uid.Comp.CosmicSiphonDelay, new EventCosmicSiphonDoAfter(), uid, args.Target)
        {
            DistanceThreshold = 2f,
            Hidden = true,
            BreakOnHandChange = true,
            BreakOnDamage = true,
            BreakOnMove = true,
            BreakOnDropItem = true,
            MovementThreshold = 0.5f, // Default 0.3f, slightly larger tolerance for movement
        };
        args.Handled = true;
        _doAfter.TryStartDoAfter(doargs);
    }
}
