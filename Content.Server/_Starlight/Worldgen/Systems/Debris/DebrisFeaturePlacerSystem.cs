using System.Numerics;
using Content.Server.Worldgen.Components.Debris;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

// ReSharper disable CheckNamespace

namespace Content.Server.Worldgen.Systems.Debris;

public sealed partial class DebrisFeaturePlacerSystem
{
    [Dependency] private IPrototypeManager _slPrototypeManager = default!;

    private bool HasSizeBasedCollision(string debrisProtoId, MapId mapId, Vector2 point, float safetyZoneRadius)
    {
        var prototype = _slPrototypeManager.Index<EntityPrototype>(debrisProtoId);
        if (!prototype.TryComp<BlobFloorPlanBuilderComponent>(out var floorPlan, EntityManager.ComponentFactory))
            return false;

        var outerRadius = floorPlan.Radius + 1;
        if (outerRadius <= safetyZoneRadius)
            return false;

        return HasCollisions(mapId, Box2.UnitCentered.Enlarged(outerRadius).Translated(point));
    }
}
