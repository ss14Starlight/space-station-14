using System.Numerics;
using Content.Server.Physics.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Singularity.Components;
using Content.Server._Starlight.Singularity.EntitySystems;
using Content.Server._Starlight.Singularity.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Friction;
using Content.Shared.Physics;
using Content.Shared._Starlight.Singularity.Components;
using Content.Shared.Singularity.Components;
using Content.Shared.Singularity.EntitySystems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Controllers;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Random;

namespace Content.Server._Starlight.Singularity.Controllers;

internal sealed partial class SingularitySpiralController : VirtualController
{
    private const float MaxSpiralSpeed = 1.25f;
    private const float MinReliableSpiralSpeed = 0.1f;
    // Sets a steering rate of about 0.1 radians per second at the speed cap.
    private const float SpiralSteeringTime = 10f;
    private const float MaxSpiralAcceleration = MaxSpiralSpeed / SpiralSteeringTime;
    private const float ContainmentRepulsionAccelerationMultiplier = 2f;
    private const float MaxSingularityEventHorizonRadius = SharedSingularitySystem.MaxSingularityLevel - 0.5f;
    private const float ContainmentDistanceRegenerationMargin = 1f;
    private const float MaxContainmentDistanceRegeneration =
        MaxSingularityEventHorizonRadius + ContainmentDistanceRegenerationMargin;
    private const float MinimumBounceAngleDegrees = 15f;
    private const float MinimumBounceTangentSpeed = MaxSpiralSpeed * 0.05f;
    private const float MaximumBounceTangentJitter = MaxSpiralSpeed * 0.1f;
    private static readonly float MinimumBounceSlope = MathF.Tan(MinimumBounceAngleDegrees * MathF.PI / 180f);

    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private WhiteHoleSystem _whiteHole = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private PowerReceiverSystem _powerReceiver = default!;
    [Dependency] private IRobustRandom _random = default!;

    private readonly HashSet<EntityUid> _singularityAffectedEntities = new();
    private readonly HashSet<EntityUid> _nearbyEntities = new();
    private readonly List<EntityUid> _staleContainmentFields = new();

    public override void Initialize()
    {
        UpdatesAfter.Add(typeof(TileFrictionController));
        base.Initialize();
    }

    [SubscribeLocalEvent]
    private void OnSpiralMapInit(EntityUid uid, SingularitySpiralComponent component, ref MapInitEvent args)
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
            var initialRadius = radialOffset.Length();
            component.InitialOrbitRadius ??= initialRadius;
            component.WhiteHoleDistanceReferenceRadius ??= component.InitialOrbitRadius;
            component.OrbitDirection = Vector2.Normalize(radialOffset);
        }

        _whiteHole.EnsureWhiteHoleForSingularity(uid);
    }

    [SubscribeLocalEvent]
    private void OnContainmentFieldCollide(EntityUid uid, SingularitySpiralComponent spiral, ref StartCollideEvent args)
    {
        if (!args.OurFixture.Hard || !args.OtherFixture.Hard || !HasComp<ContainmentFieldComponent>(args.OtherEntity))
            return;

        spiral.ContainmentFieldContacts.TryGetValue(args.OtherEntity, out var count);
        spiral.ContainmentFieldContacts[args.OtherEntity] = count + 1;

        var singularityCoordinates = _transform.GetMapCoordinates(uid);
        var fieldCoordinates = _transform.GetMapCoordinates(args.OtherEntity);
        if (singularityCoordinates.MapId != fieldCoordinates.MapId)
            return;

        var fieldToSingularity = singularityCoordinates.Position - fieldCoordinates.Position;
        var awayFromField = args.WorldNormal;
        var incomingVelocity = args.OurBody.LinearVelocity;
        if (awayFromField.LengthSquared() > 0.0001f)
        {
            awayFromField = Vector2.Normalize(awayFromField);
            if (fieldToSingularity.LengthSquared() > 0.0001f &&
                Vector2.Dot(awayFromField, fieldToSingularity) < 0f)
            {
                awayFromField = -awayFromField;
            }
        }
        else
        {
            awayFromField = fieldToSingularity;
        }

        if (awayFromField.LengthSquared() <= 0.0001f)
            return;

        awayFromField = Vector2.Normalize(awayFromField);
        var approachSpeed = -Vector2.Dot(incomingVelocity, awayFromField);
        if (approachSpeed <= spiral.PendingContainmentApproachSpeed)
            return;

        var firstBounceThisStep = spiral.PendingContainmentApproachSpeed <= 0f;
        spiral.PendingContainmentBounceNormal = awayFromField;
        spiral.PendingContainmentApproachSpeed = approachSpeed;
        spiral.PendingContainmentBounceRestitution = MathF.Max(
            args.OurFixture.Restitution,
            args.OtherFixture.Restitution);

        if (firstBounceThisStep)
            RegenerateWhiteHoleDistance(spiral, Vector2.Distance(singularityCoordinates.Position, spiral.OrbitAnchor ?? singularityCoordinates.Position));
    }

    [SubscribeLocalEvent]
    private void OnContainmentFieldEndCollide(EntityUid uid, SingularitySpiralComponent spiral, ref EndCollideEvent args)
    {
        if (!args.OurFixture.Hard || !args.OtherFixture.Hard)
            return;

        if (!spiral.ContainmentFieldContacts.TryGetValue(args.OtherEntity, out var count))
            return;

        if (count <= 1)
            spiral.ContainmentFieldContacts.Remove(args.OtherEntity);
        else
            spiral.ContainmentFieldContacts[args.OtherEntity] = count - 1;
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

            _physics.SetLinearDamping(uid, physics, 0f);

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
            var radius = MathF.Sqrt(radiusSquared);

            var radial = radiusSquared > 0.0001f
                ? radialOffset / radius
                : spiral.OrbitDirection;
            var tangential = new Vector2(-radial.Y, radial.X);
            var targetSpiralVelocity = -radial * spiral.InwardSpeed + tangential * spiral.TangentialSpeed;
            var targetDirection = targetSpiralVelocity.LengthSquared() > 0.0001f
                ? Vector2.Normalize(targetSpiralVelocity)
                : -radial;
            var attractionAcceleration = targetDirection * MaxSpiralAcceleration;

            _staleContainmentFields.Clear();
            var repulsionAcceleration = Vector2.Zero;
            foreach (var (fieldUid, _) in spiral.ContainmentFieldContacts)
            {
                if (!TryComp<ContainmentFieldComponent>(fieldUid, out _))
                {
                    _staleContainmentFields.Add(fieldUid);
                    continue;
                }

                var fieldCoordinates = _transform.GetMapCoordinates(fieldUid);
                if (fieldCoordinates.MapId != coordinates.MapId)
                {
                    _staleContainmentFields.Add(fieldUid);
                    continue;
                }

                var awayFromField = coordinates.Position - fieldCoordinates.Position;
                if (awayFromField.LengthSquared() > 0.0001f)
                {
                    repulsionAcceleration += Vector2.Normalize(awayFromField) *
                                             (MaxSpiralAcceleration * ContainmentRepulsionAccelerationMultiplier);
                }
            }

            foreach (var fieldUid in _staleContainmentFields)
                spiral.ContainmentFieldContacts.Remove(fieldUid);

            var acceleration = attractionAcceleration + repulsionAcceleration;
            var accelerationLengthSquared = acceleration.LengthSquared();
            if (accelerationLengthSquared > MaxSpiralAcceleration * MaxSpiralAcceleration)
                acceleration = Vector2.Normalize(acceleration) * MaxSpiralAcceleration;

            var currentDirection = physics.LinearVelocity.LengthSquared() > MinReliableSpiralSpeed * MinReliableSpiralSpeed
                ? Vector2.Normalize(physics.LinearVelocity)
                : targetDirection;
            var steeringDirection = acceleration.LengthSquared() > 0.0001f
                ? Vector2.Normalize(acceleration)
                : currentDirection;
            var angleToSteeringDirection = MathF.Atan2(
                currentDirection.X * steeringDirection.Y - currentDirection.Y * steeringDirection.X,
                Vector2.Dot(currentDirection, steeringDirection));
            var hasFieldRepulsion = repulsionAcceleration.LengthSquared() > 0.0001f;
            var maxTurnAngle = hasFieldRepulsion
                ? MaxSpiralAcceleration / MaxSpiralSpeed * MathF.Max(frameTime, 0f)
                : MathF.PI;
            var turnAngle = Math.Clamp(angleToSteeringDirection, -maxTurnAngle, maxTurnAngle);
            var sinTurn = MathF.Sin(turnAngle);
            var cosTurn = MathF.Cos(turnAngle);
            var steeredDirection = new Vector2(
                currentDirection.X * cosTurn - currentDirection.Y * sinTurn,
                currentDirection.X * sinTurn + currentDirection.Y * cosTurn);
            var velocity = steeredDirection * MaxSpiralSpeed;

            _physics.SetLinearVelocity(uid, velocity, body: physics);
        }
    }

    public override void UpdateAfterSolve(bool prediction, float frameTime)
    {
        base.UpdateAfterSolve(prediction, frameTime);

        var query = EntityQueryEnumerator<SingularitySpiralComponent, PhysicsComponent>();
        while (query.MoveNext(out var uid, out var spiral, out var physics))
        {
            var velocity = physics.LinearVelocity;
            if (spiral.PendingContainmentApproachSpeed > 0f &&
                spiral.PendingContainmentBounceNormal.LengthSquared() > 0.0001f)
            {
                var normal = Vector2.Normalize(spiral.PendingContainmentBounceNormal);
                var tangent = new Vector2(-normal.Y, normal.X);
                var normalSpeed = Vector2.Dot(velocity, normal);
                var tangentSpeed = Vector2.Dot(velocity, tangent);

                normalSpeed = normalSpeed < 0f
                    ? -normalSpeed * spiral.PendingContainmentBounceRestitution
                    : MathF.Max(
                        normalSpeed,
                        spiral.PendingContainmentApproachSpeed * spiral.PendingContainmentBounceRestitution);

                tangentSpeed += _random.NextFloat(-MaximumBounceTangentJitter, MaximumBounceTangentJitter);
                if (MathF.Abs(tangentSpeed) < MinimumBounceTangentSpeed)
                    tangentSpeed = (_random.Prob(0.5f) ? -1f : 1f) * MinimumBounceTangentSpeed;

                normalSpeed = MathF.Max(normalSpeed, MathF.Abs(tangentSpeed) * MinimumBounceSlope);
                velocity = normal * normalSpeed + tangent * tangentSpeed;

                spiral.PendingContainmentBounceNormal = Vector2.Zero;
                spiral.PendingContainmentApproachSpeed = 0f;
                spiral.PendingContainmentBounceRestitution = 0f;
            }

            var speedSquared = velocity.LengthSquared();
            if (speedSquared <= MinReliableSpiralSpeed * MinReliableSpiralSpeed)
                continue;

            _physics.SetLinearVelocity(
                uid,
                velocity * (MaxSpiralSpeed / MathF.Sqrt(speedSquared)),
                body: physics);
        }
    }

    private static void RegenerateWhiteHoleDistance(SingularitySpiralComponent spiral, float orbitRadius)
    {
        if (spiral.InitialOrbitRadius is not { } initialRadius ||
            initialRadius <= 0.0001f ||
            orbitRadius <= 0.0001f ||
            spiral.WhiteHoleOrbitRadius <= 0f)
        {
            return;
        }

        var referenceRadius = spiral.WhiteHoleDistanceReferenceRadius is { } currentReferenceRadius &&
                              currentReferenceRadius > 0.0001f
            ? currentReferenceRadius
            : initialRadius;
        var holeRadius = orbitRadius * spiral.WhiteHoleOrbitRadius / referenceRadius;
        var currentPairDistance = orbitRadius + holeRadius;
        var initialPairDistance = initialRadius + spiral.WhiteHoleOrbitRadius;
        var availableRegeneration = initialPairDistance - currentPairDistance;
        if (availableRegeneration <= 0f)
            return;

        var restoredHoleRadius = holeRadius + MathF.Min(availableRegeneration, MaxContainmentDistanceRegeneration);
        spiral.WhiteHoleDistanceReferenceRadius = orbitRadius * spiral.WhiteHoleOrbitRadius / restoredHoleRadius;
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
        spiral.WhiteHoleDistanceReferenceRadius = spiral.InitialOrbitRadius;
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
