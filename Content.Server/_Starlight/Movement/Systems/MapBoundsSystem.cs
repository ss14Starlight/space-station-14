using System.Numerics;
using Content.Server.Worldgen.Components.Debris;
using Content.Server.Worldgen.Systems.Debris;
using Content.Shared.Movement.Components;
using Robust.Shared.Physics.Systems;

// ReSharper disable CheckNamespace
namespace Content.Server.Movement.Systems;

public sealed partial class MapBoundsSystem : EntitySystem
{
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;

    [SubscribeLocalEvent<DebrisFeaturePlacerControllerComponent, PrePlaceDebrisFeatureEvent>]
    private void OnPrePlaceDebrisFeature(Entity<DebrisFeaturePlacerControllerComponent> ent, ref PrePlaceDebrisFeatureEvent args)
    {
        var map = _xform.GetMap(args.Coords);
        if (!TryComp<MapBoundsComponent>(map, out var mapBounds) || mapBounds == null)
            return;

        var distSquared = Vector2.DistanceSquared(args.Coords.Position, Vector2.Zero);
        if (distSquared >= Math.Pow(mapBounds.Radius, 2))
            args.Handled = true;
    }

    [SubscribeLocalEvent<TransformComponent, MoveEvent>]
    private void OnMovement(Entity<TransformComponent> ent, ref MoveEvent args)
    {
        var map = _xform.GetMap(args.NewPosition);
        if (!TryComp<MapBoundsComponent>(map, out var mapBounds) || mapBounds == null)
            return;

        var distSquared = Vector2.DistanceSquared(args.NewPosition.Position, Vector2.Zero);
        if (distSquared < Math.Pow(mapBounds.Radius, 2))
            return;

        _physics.ApplyLinearImpulse(ent.Owner, (Vector2.Zero - args.NewPosition.Position).Normalized() * (MathF.Sqrt(distSquared) - mapBounds.Radius) * mapBounds.BaseImpulseVelocity);
    }
}