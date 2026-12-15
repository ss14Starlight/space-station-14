using Content.Shared._Starlight.CosmicCult.Components;
using Content.Shared._Starlight.NullSpace.Components;
using Content.Shared.DoAfter;
using Content.Shared.NPC;

namespace Content.Shared._Starlight.CosmicCult;

public abstract partial class SharedCosmicCultSystem
{
    private void OnCosmicFragmentation(Entity<CosmicCultComponent> ent, ref EventCosmicFragmentation args)
    {
        if (args.Handled || !ent.Comp.CosmicEmpowered || HasComp<ActiveNPCComponent>(args.Target) || !_mobState.IsAlive(args.Target))
        {
            if (_net.IsServer)
                _popup.PopupEntity(Loc.GetString("cosmicability-generic-fail"), ent, ent);
            return;
        }

        foreach (var entity in _lookup.GetEntitiesIntersecting(Transform(ent).Coordinates))
            if (HasComp<NullSpaceBlockerComponent>(entity))
            {
                if (_net.IsServer)
                    _popup.PopupEntity(Loc.GetString("cosmicability-generic-fail"), ent, ent);
                return;
            }

        var doargs = new DoAfterArgs(EntityManager, ent, ent.Comp.CosmicSiphonDelay, new EventCosmicFragmentationDoAfter(), ent, args.Target)
        {
            DistanceThreshold = 2f,
            Hidden = false,
            BreakOnHandChange = true,
            BreakOnDamage = true,
            BreakOnMove = true,
            BreakOnDropItem = true,
        };
        args.Handled = true;
        _doAfter.TryStartDoAfter(doargs);
        AfterPress(ent);
    }
}
