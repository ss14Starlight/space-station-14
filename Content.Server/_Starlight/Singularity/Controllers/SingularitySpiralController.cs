using System.Numerics;
using Content.Server.Physics.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Singularity.Components;
using Content.Server._Starlight.Singularity.EntitySystems;
using Content.Server._Starlight.Singularity.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Physics;
using Content.Shared.Singularity.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Controllers;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;

namespace Content.Server._Starlight.Singularity.Controllers;

internal sealed partial class SingularitySpiralController : VirtualController
{
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private WhiteHoleSystem _whiteHole = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private PowerReceiverSystem _powerReceiver = default!;

    private readonly HashSet<EntityUid> _singularityAffectedEntities = new();
    private readonly HashSet<EntityUid> _nearbyEntities = new();

    [SubscribeLocalEvent]
    private void OnSpiralStartup(EntityUid uid, SingularitySpiralComponent component, ComponentStartup args)
    {
        RemComp<RandomWalkComponent>(uid);
        var coordinates = _transform.GetMapCoordinates(uid);
        if (coordinates.MapId == MapId.Nullspace) return;

        var attractor = FindNearestPoweredAttractor(coordinates.MapId, coordinates.Position);
        if (attractor is { } beacon)
        {
            component.OrbitAnchorEntity = beacon.Uid;
            component.OrbitAnchor = beacon.Position;
        }
        else
        {
            component.OrbitAnchorEntity = null;
            component.OrbitAnchor ??= FindLargestNearbyGridCenter(
                    coordinates.MapId,
                    coordinates.Position,
                    component.WhiteHoleOrbitRadius)
                ?? coordinates.Position;
        }

        var radialOffset = coordinates.Position - component.OrbitAnchor.Value;
        if (radialOffset.LengthSquared() > 0.0001f)
        {
            component.InitialOrbitRadius ??= radialOffset.Length();
            component.OrbitDirection = Vector2.Normalize(radialOffset);
        }

        _whiteHole.EnsureWhiteHoleForSingularity(uid);
    }

    public override void UpdateBeforeSolve(bool prediction, float frameTime)
    {
        base.UpdateBeforeSolve(prediction, frameTime);

        _singularityAffectedEntities.Clear();
        var gravityWellQuery = EntityQueryEnumerator<SingularityComponent, GravityWellComponent, TransformComponent>();
        while (gravityWellQuery.MoveNext(out var wellUid, out _, out var gravityWell, out _))
        {
            if (gravityWell.BaseRadialAcceleration <= 0f || gravityWell.MaxRange <= 0f)
                continue;

            var coordinates = _transform.GetMapCoordinates(wellUid);
            if (coordinates.MapId == MapId.Nullspace)
                continue;

            _nearbyEntities.Clear();
            _lookup.GetEntitiesInRange(
                coordinates.MapId,
                coordinates.Position,
                gravityWell.MaxRange,
                _nearbyEntities,
                flags: LookupFlags.Dynamic | LookupFlags.Sundries);

            foreach (var entity in _nearbyEntities)
            {
                if (entity == wellUid ||
                    HasComp<GravityWellComponent>(entity) ||
                    HasComp<MapComponent>(entity) ||
                    HasComp<MapGridComponent>(entity) ||
                    !TryComp<PhysicsComponent>(entity, out var physics) ||
                    physics.BodyType != BodyType.Dynamic ||
                    physics.CollisionLayer == (int) CollisionGroup.GhostImpassable ||
                    (TryComp<MovedByPressureComponent>(entity, out var movedByPressure) &&
                     !movedByPressure.Enabled))
                    continue;

                _singularityAffectedEntities.Add(entity);
            }
        }

        var query = EntityQueryEnumerator<SingularitySpiralComponent, SingularityComponent, PhysicsComponent>();
        while (query.MoveNext(out var uid, out var spiral, out _, out var physics))
        {
            var coordinates = _transform.GetMapCoordinates(uid);
            if (coordinates.MapId == MapId.Nullspace)
                continue;

            if (spiral.OrbitAnchorEntity is null &&
                FindNearestPoweredAttractor(coordinates.MapId, coordinates.Position) is { } newAttractor)
            {
                spiral.OrbitAnchorEntity = newAttractor.Uid;
                SetOrbitAnchor(spiral, coordinates.Position, newAttractor.Position);
            }

            var followAttractor = false;
            if (spiral.OrbitAnchorEntity is { } attractorUid &&
                TryComp<SingularityAttractorComponent>(attractorUid, out _) &&
                TryComp(attractorUid, out TransformComponent? attractorTransform) &&
                attractorTransform.MapID == coordinates.MapId &&
                _powerReceiver.IsPowered(attractorUid))
            {
                var attractorCoordinates = _transform.GetMapCoordinates(attractorUid);
                if (attractorCoordinates.MapId == coordinates.MapId)
                {
                    spiral.OrbitAnchor = attractorCoordinates.Position;
                    followAttractor = true;
                }
            }

            if (!followAttractor && spiral.OrbitAnchorEntity is not null)
            {
                spiral.OrbitAnchorEntity = null;
                var gridAnchor = FindLargestNearbyGridCenter(
                                     coordinates.MapId,
                                     coordinates.Position,
                                     spiral.WhiteHoleOrbitRadius)
                                 ?? coordinates.Position;
                SetOrbitAnchor(spiral, coordinates.Position, gridAnchor);
            }

            if (spiral.OrbitAnchor is not { } orbitAnchor)
                continue;

            var radialOffset = coordinates.Position - orbitAnchor;
            var radiusSquared = radialOffset.LengthSquared();
            if (radiusSquared <= 0.0001f)
            {
                var tangent = new Vector2(-spiral.OrbitDirection.Y, spiral.OrbitDirection.X);
                var fallbackVelocity = -spiral.OrbitDirection * spiral.InwardSpeed
                                       + tangent * spiral.TangentialSpeed;
                _physics.SetLinearVelocity(uid, fallbackVelocity, body: physics);
                continue;
            }

            var radial = radialOffset / MathF.Sqrt(radiusSquared);
            var tangential = new Vector2(-radial.Y, radial.X);
            var velocity = -radial * spiral.InwardSpeed + tangential * spiral.TangentialSpeed;
            _physics.SetLinearVelocity(uid, velocity, body: physics);
        }
    }

    [SubscribeLocalEvent]
    private void OnPreventCollide(ref PreventCollideEvent args)
    {
        if (args.Cancelled ||
            args.OurBody.BodyType != BodyType.Dynamic ||
            args.OtherBody.BodyType != BodyType.Dynamic ||
            !_singularityAffectedEntities.Contains(args.OurEntity) ||
            !_singularityAffectedEntities.Contains(args.OtherEntity))
            return;

        args.Cancelled = true;
    }

    private (EntityUid Uid, Vector2 Position)? FindNearestPoweredAttractor(MapId mapId, Vector2 position)
    {
        var nearestDistanceSquared = float.PositiveInfinity;
        (EntityUid Uid, Vector2 Position)? nearestAttractor = null;
        var query = EntityQueryEnumerator<SingularityAttractorComponent, TransformComponent>();

        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID != mapId || !_powerReceiver.IsPowered(uid))
                continue;

            var coordinates = _transform.GetMapCoordinates(uid);
            if (coordinates.MapId != mapId)
                continue;

            var distanceSquared = Vector2.DistanceSquared(position, coordinates.Position);
            if (distanceSquared >= nearestDistanceSquared)
                continue;

            nearestDistanceSquared = distanceSquared;
            nearestAttractor = (uid, coordinates.Position);
        }

        return nearestAttractor;
    }

    private static void SetOrbitAnchor(SingularitySpiralComponent spiral, Vector2 singularityPosition, Vector2 orbitAnchor)
    {
        spiral.OrbitAnchor = orbitAnchor;
        var radialOffset = singularityPosition - orbitAnchor;
        if (radialOffset.LengthSquared() <= 0.0001f)
            return;

        spiral.InitialOrbitRadius = radialOffset.Length();
        spiral.OrbitDirection = Vector2.Normalize(radialOffset);
    }

    private Vector2? FindLargestNearbyGridCenter(MapId mapId, Vector2 position, float whiteHoleOrbitRadius)
    {
        var candidates = new List<(Vector2 Center, float Area, float DistanceSquared)>();
        var nearestDistanceSquared = float.PositiveInfinity;
        Vector2? nearestGridCenter = null;
        var query = EntityQueryEnumerator<MapGridComponent, TransformComponent>();

        while (query.MoveNext(out var gridUid, out var grid, out var gridXform))
        {
            if (gridXform.MapID != mapId)
                continue;

            var size = grid.LocalAABB.Size;
            var area = size.X * size.Y;
            if (!float.IsFinite(area) || area <= 0f)
                continue;

            var gridCenter = _transform.ToMapCoordinates(new EntityCoordinates(gridUid, grid.LocalAABB.Center));
            if (gridCenter.MapId != mapId)
                continue;

            var distanceSquared = Vector2.DistanceSquared(position, gridCenter.Position);
            candidates.Add((gridCenter.Position, area, distanceSquared));

            if (!(distanceSquared < nearestDistanceSquared))
                continue;

            nearestDistanceSquared = distanceSquared;
            nearestGridCenter = gridCenter.Position;
        }

        if (nearestGridCenter is null)
            return null;

        // Use the distance to the estimated pair midpoint instead of a fixed map-wide search radius.
        var pairMidpointSearchRadius = (MathF.Sqrt(nearestDistanceSquared) + whiteHoleOrbitRadius) * 0.5f;
        var searchRadiusSquared = pairMidpointSearchRadius * pairMidpointSearchRadius;
        var largestArea = 0f;
        Vector2? largestGridCenter = null;

        foreach (var (center, area, distanceSquared) in candidates)
        {
            if (distanceSquared > searchRadiusSquared || area <= largestArea)
                continue;

            largestArea = area;
            largestGridCenter = center;
        }

        return largestGridCenter;
    }
}
