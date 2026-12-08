using System.Numerics;
using Content.Shared._Starlight.Weapons.Ranged.Modules;
using Content.Shared.Hands.Components;
using Content.Shared.Physics;
using Robust.Client.Graphics;
using Robust.Shared.Containers;
using Robust.Shared.Enums;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;

namespace Content.Client._Starlight.Weapons.Ranged.Modules;

public sealed class WeaponLaserOverlay : Robust.Client.Graphics.Overlay
{
    [Dependency] private IEntityManager _entMan = default!;

    private readonly SharedContainerSystem _container;
    private readonly SharedTransformSystem _transform;
    private readonly SharedPhysicsSystem _physics;

    private const float Range = 10f;
    private const float MuzzleDistance = 0.45f;

    private static readonly Color Beam = Color.Red.WithAlpha(0.45f);
    private static readonly Color Dot = Color.FromHex("#ff3030");

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    public WeaponLaserOverlay()
    {
        IoCManager.InjectDependencies(this);
        _container = _entMan.System<SharedContainerSystem>();
        _transform = _entMan.System<SharedTransformSystem>();
        _physics = _entMan.System<SharedPhysicsSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var query = _entMan.EntityQueryEnumerator<WeaponModuleSlotsComponent>();
        while (query.MoveNext(out var gun, out var slots))
        {
            if (!slots.LaserOn || !slots.HasLaser)
                continue;

            if (!_container.TryGetContainingContainer(gun, out var container) ||
                !_entMan.HasComponent<HandsComponent>(container.Owner))
                continue;

            var holder = container.Owner;
            var (position, rotation) = _transform.GetWorldPositionRotation(holder);
            var mapId = _transform.GetMapId(holder);
            if (mapId != args.MapId)
                continue;

            var direction = rotation.RotateVec(new Vector2(0, -1));
            var origin = position + direction * MuzzleDistance;
            if (!args.WorldBounds.Contains(origin) && !args.WorldBounds.Contains(origin + direction * Range))
                continue;

            var end = origin + direction * Range;
            var ray = new CollisionRay(origin, direction, (int) CollisionGroup.BulletImpassable);
            var nearest = Range;
            foreach (var hit in _physics.IntersectRay(mapId, ray, Range, holder, returnOnFirstHit: false))
            {
                if (hit.Distance >= nearest)
                    continue;

                nearest = hit.Distance;
                end = hit.HitPos;
            }

            handle.DrawLine(origin, end, Beam);
            handle.DrawCircle(end, 0.06f, Dot);
        }
    }
}
