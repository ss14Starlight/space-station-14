using System.Numerics;
using Content.Server.Worldgen.Components.Debris;
using Content.Server.Worldgen.Systems.Debris;
using Content.Shared._Starlight.Movement.Components;
using Content.Shared.Movement.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.Movement.Systems;

public sealed partial class MapBoundsSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;

    // MoveEvent can be raised more than once for an entity during a simulation tick.
    private GameTick _correctionTick;
    private readonly HashSet<EntityUid> _correctedThisTick = new();

    [SubscribeLocalEvent]
    private void OnPrePlaceDebrisFeature(Entity<DebrisFeaturePlacerControllerComponent> ent, ref PrePlaceDebrisFeatureEvent args)
    {
        var map = _xform.GetMap(args.Coords);
        if (!TryComp<MapBoundsComponent>(map, out var mapBounds) || mapBounds == null)
            return;

        var distSquared = Vector2.DistanceSquared(args.Coords.Position, Vector2.Zero);
        if (distSquared >= Math.Pow(mapBounds.Radius, 2))
            args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnMovement(Entity<TransformComponent> ent, ref MoveEvent args)
    {
        var map = _xform.GetMap(args.NewPosition);
        if (!TryComp<MapBoundsComponent>(map, out var mapBounds) || mapBounds == null)
            return;

        var distSquared = Vector2.DistanceSquared(args.NewPosition.Position, Vector2.Zero);
        if (distSquared < Math.Pow(mapBounds.Radius, 2))
            return;

        var distance = MathF.Sqrt(distSquared);
        var distanceOutside = distance - mapBounds.Radius;
        if (!float.IsFinite(distance) ||
            !float.IsFinite(distanceOutside) ||
            !float.IsFinite(mapBounds.BaseImpulseVelocity) ||
            !float.IsFinite(mapBounds.MaxReturnVelocity) ||
            !float.IsFinite(mapBounds.MaxReturnAcceleration) ||
            distance <= 0f ||
            mapBounds.BaseImpulseVelocity <= 0f ||
            mapBounds.MaxReturnVelocity <= 0f ||
            mapBounds.MaxReturnAcceleration <= 0f ||
            _timing.TickRate <= 0 ||
            !TryComp<PhysicsComponent>(ent.Owner, out var body) ||
            body.BodyType != BodyType.Dynamic ||
            body.FixturesMass <= 0f)
        {
            return;
        }

        var inwardDirection = -args.NewPosition.Position / distance;
        var desiredInwardSpeed = MathF.Min(
            distanceOutside * MathF.Max(mapBounds.BaseImpulseVelocity, 0f),
            mapBounds.MaxReturnVelocity);
        var currentInwardSpeed = Vector2.Dot(body.LinearVelocity, inwardDirection);
        var maxVelocityChange = mapBounds.MaxReturnAcceleration / _timing.TickRate;
        var velocityChange = Math.Clamp(
            desiredInwardSpeed - currentInwardSpeed,
            -maxVelocityChange,
            maxVelocityChange);

        if (!float.IsFinite(velocityChange) || velocityChange == 0f || !TryMarkCorrection(ent.Owner))
            return;

        _physics.ApplyLinearImpulse(ent.Owner, inwardDirection * velocityChange * body.FixturesMass, body: body);
    }

    private bool TryMarkCorrection(EntityUid uid)
    {
        var tick = _timing.CurTick;
        if (_correctionTick != tick)
        {
            _correctionTick = tick;
            _correctedThisTick.Clear();
        }

        return _correctedThisTick.Add(uid);
    }
}
