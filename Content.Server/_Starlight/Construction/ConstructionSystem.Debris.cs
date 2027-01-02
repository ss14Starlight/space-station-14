using Content.Server.Construction.Components;
using Content.Server.Worldgen.Components.Debris;

// ReSharper disable CheckNamespace
namespace Content.Server.Construction;

public sealed partial class ConstructionSystem
{
    [SubscribeLocalEvent]
    private void OnConstructionMapInit(Entity<ConstructionComponent> ent, ref MapInitEvent args)
    {
        if (!TryComp(ent.Owner, out TransformComponent? _))
            return;

        var grid = _transformSystem.GetGrid(ent.Owner);
        if (grid is not { } gridUid)
            return;

        // Keep ownership so worldgen debris population can spawn tracked mobs.
        if (HasComp<SimpleFloorPlanPopulatorComponent>(gridUid))
            return;

        RemComp<OwnedDebrisComponent>(gridUid);
    }
}
