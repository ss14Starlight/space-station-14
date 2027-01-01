using System.Linq;
using System.Numerics;
using Content.Server._Starlight.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared._Starlight.Weapons.Gunnery;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Physics;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.Weapons.Gunnery;

public sealed partial class GunneryConsoleSystem : EntitySystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private ShuttleConsoleSystem _console = default!;
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;

    private static readonly TimeSpan _activeUpdateInterval = TimeSpan.FromMilliseconds(250);

    public override void Initialize()
    {
        base.Initialize();

        Subs.BuiEvents<GunneryConsoleComponent>(GunneryConsoleUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnOpened);
            subs.Event<GunneryConsoleFireMessage>(OnFireMessage);
            subs.Event<GunneryConsoleGuidanceMessage>(OnGuidanceMessage);
        });
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = AllEntityQuery<GunneryConsoleComponent>();
        while (query.MoveNext(out var uid, out var comp))
            UpdateState(uid, comp);
    }

    #region Events

    private void OnOpened(EntityUid uid, GunneryConsoleComponent comp, BoundUIOpenedEvent args)
        => UpdateState(uid, comp, true);

    [SubscribeLocalEvent]
    private void OnGuidedProjectileStartup(EntityUid uid, GuidedProjectileComponent guided, ComponentStartup args)
    {
        var threshold = TimeSpan.FromMilliseconds(200);

        var consoleQuery = AllEntityQuery<GunneryConsoleComponent, TransformComponent>();
        while (consoleQuery.MoveNext(out var consoleUid, out var consoleComp, out _))
        {
            if (_timing.CurTime - consoleComp.LastFireTime > threshold)
                continue;

            // Claim this projectile and immediately enable tracking toward the fire target.
            guided.Controller = consoleUid;
            guided.SteeringTarget = consoleComp.LastFireTargetPos;
            guided.Active = true;
            consoleComp.TrackedGuidedProjectile = uid;
            break;
        }
    }

    private bool CannonBlocked(EntityUid cannon, float maxRange, Vector2 cannonPos, Vector2 targetPos)
    {
        // Direction should point from the cannon toward the target.
        var direction = targetPos - cannonPos;
        var gridUid = Transform(cannon).GridUid;

        if (direction.Length() <= 0 || gridUid is null)
            return false;

        var ray = new CollisionRay(cannonPos, direction.Normalized(), collisionMask: (int)(CollisionGroup.Opaque | CollisionGroup.Impassable));
        var rayDistance = Math.Min(direction.Length(), maxRange);

        bool IgnoreList(EntityUid entity, EntityUid source) => entity == source || Transform(entity).GridUid != gridUid;

        var raycastResults = _physics.IntersectRayWithPredicate(
            Transform(cannon).MapID,
            ray,
            cannon,
            IgnoreList,
            rayDistance,
            returnOnFirstHit: true
        ).ToList();

        return raycastResults.Count != 0;
    }

    private void OnFireMessage(EntityUid uid, GunneryConsoleComponent comp, GunneryConsoleFireMessage msg)
    {
        var cannon = GetEntity(msg.Cannon);
        if (!TryComp<GunComponent>(cannon, out var gunComp))
            return;

        if (!TryComp<GunneryTrackableComponent>(cannon, out _))
            return;
        var consoleGrid = Transform(uid).GridUid;
        if (consoleGrid == null || Transform(cannon).GridUid != consoleGrid)
            return;

        var targetCoords = GetCoordinates(msg.Target);

        var cannonMapPos = _transform.GetMapCoordinates(cannon);
        var targetMapPos = _transform.ToMapCoordinates(targetCoords);
        if (cannonMapPos.MapId == targetMapPos.MapId)
        {
            var aimAngle = (targetMapPos.Position - cannonMapPos.Position).ToAngle() + new Angle(Math.PI / 2);
            _transform.SetWorldRotation(cannon, aimAngle);
        }

        var cannonGridUid = Transform(cannon).GridUid;
        if (cannonGridUid != null
            && cannonMapPos.MapId == targetMapPos.MapId
            && _map.TryFindGridAt(targetMapPos, out var targetGridUid, out _)
            && targetGridUid == cannonGridUid.Value)
            return;

        if (TryComp<RadarConsoleComponent>(uid, out var radar) && CannonBlocked(cannon, radar.MaxRange, cannonMapPos.Position, targetMapPos.Position))
            return;

        comp.LastFireTime = _timing.CurTime;
        comp.LastFireTargetPos = targetMapPos.Position;

        _gun.AttemptShoot(cannon, (cannon, gunComp), targetCoords);
    }

    private void OnGuidanceMessage(EntityUid uid, GunneryConsoleComponent comp, GunneryConsoleGuidanceMessage msg)
    {
        if (comp.TrackedGuidedProjectile == null || !Exists(comp.TrackedGuidedProjectile.Value))
        {
            comp.TrackedGuidedProjectile = FindControlledProjectile(uid);
            if (comp.TrackedGuidedProjectile == null)
                return;
        }

        if (!TryComp<GuidedProjectileComponent>(comp.TrackedGuidedProjectile.Value, out var guided))
        {
            comp.TrackedGuidedProjectile = null;
            return;
        }

        var targetMapCoords = _transform.ToMapCoordinates(GetCoordinates(msg.Target));
        guided.SteeringTarget = targetMapCoords.Position;
        guided.Active = true;
        guided.Controller = uid;
    }

    #endregion

    #region State Building

    private void UpdateState(EntityUid uid, GunneryConsoleComponent comp, bool forceUpdate = false)
    {
        if (!_ui.IsUiOpen(uid, GunneryConsoleUiKey.Key))
            return;

        if (!forceUpdate && comp.LastInterfaceUpdateTime + _activeUpdateInterval >= _timing.CurTime)
            return;

        comp.LastInterfaceUpdateTime = _timing.CurTime;

        var xform = Transform(uid);

        var gridId = xform.GridUid;
        var consoleMapCoords = _transform.GetMapCoordinates(uid);
        var serverfound = false;

        if (gridId != null && HasComp<MapGridComponent>(gridId.Value))
        {
            var gunQuery = AllEntityQuery<GunneryServerComponent, TransformComponent>();
            while (gunQuery.MoveNext(out var serverUid, out _, out var serverXform))
            {
                if (serverXform.GridUid != gridId)
                    continue;

                var gunMapCoords = _transform.GetMapCoordinates(serverUid, serverXform);
                if (gunMapCoords.MapId != consoleMapCoords.MapId)
                    continue;

                if (_power.IsPowered(serverUid))
                {
                    serverfound = true;
                    break;
                }
            }
        }

        if (!serverfound)
        {
            _ui.SetUiState(uid, GunneryConsoleUiKey.Key,
                new GunneryConsoleBoundUserInterfaceState(_console.GetNavState(uid), _console.GetDockingPortStates(), [], null, false));

            return;
        }

        EntityCoordinates? coordinates = null;
        Angle? angle = null;

        if (xform.ParentUid == xform.GridUid)
        {
            coordinates = xform.Coordinates;
            angle = xform.LocalRotation;
        }

        var dockingPortStates = _console.GetDockingPortStates();
        var navState = coordinates != null && angle != null ? _console.GetNavState(uid, coordinates.Value, angle.Value) : _console.GetNavState(uid);
        var maxRangeSq = navState.MaxRange * navState.MaxRange;

        var blipQuery = AllEntityQuery<RadarBlipComponent, TransformComponent>();
        while (blipQuery.MoveNext(out var blipUid, out var blip, out var blipXform))
        {
            if (HasComp<GunneryTrackableComponent>(blipUid))
                continue;
            if (blip.RequireInSpace && blipXform.GridUid != null)
                continue;
            if (blipXform.MapID != consoleMapCoords.MapId)
                continue;

            var blipMapCoords = _transform.GetMapCoordinates(blipUid, blipXform);
            if ((blipMapCoords.Position - consoleMapCoords.Position).LengthSquared() > maxRangeSq)
                continue;

            navState.Blips.Add(new RadarBlipData(
                GetNetCoordinates(blipXform.Coordinates),
                blip.Color,
                blip.Scale,
                blip.Shape));
        }

        var laserQuery = AllEntityQuery<RadarLaserTrackerComponent, TransformComponent>();
        while (laserQuery.MoveNext(out _, out var tracker, out var laserXform))
        {
            if (laserXform.MapID != consoleMapCoords.MapId)
                continue;
            foreach (var (origin, dir, _) in tracker.Traces)
            {
                // Only show traces from guns within radar range.
                if ((origin.Position - consoleMapCoords.Position).LengthSquared() > maxRangeSq)
                    continue;
                navState.Lasers.Add(new RadarLaserData(
                    GetNetCoordinates(laserXform.Coordinates),
                    dir,
                    tracker.MaxRange,
                    tracker.LaserColor));
            }
        }

        // Build cannon blip list: all GunneryTrackable guns on the same grid.
        var cannons = new List<CannonBlipData>();

        if (gridId != null && HasComp<MapGridComponent>(gridId.Value))
        {
            var gunQuery = AllEntityQuery<GunneryTrackableComponent, GunComponent, TransformComponent>();
            while (gunQuery.MoveNext(out var gunUid, out var trackable, out var gunComp, out var gunXform))
            {
                if (gunXform.GridUid != gridId)
                    continue;

                var gunMapCoords = _transform.GetMapCoordinates(gunUid, gunXform);
                if (gunMapCoords.MapId != consoleMapCoords.MapId)
                    continue;

                if ((gunMapCoords.Position - consoleMapCoords.Position).LengthSquared() > maxRangeSq)
                    continue;

                var cooldown = (float)Math.Max(0.0, (gunComp.NextFire - _timing.CurTime).TotalSeconds);
                var shape = TryComp<RadarBlipComponent>(gunUid, out var blip) ? blip.Shape : BlipShape.Square;
                var hasAmmo = DetectHasAmmo(gunUid);
                cannons.Add(new CannonBlipData(
                    GetNetCoordinates(gunXform.Coordinates),
                    GetNetEntity(gunUid),
                    MetaData(gunUid).EntityName,
                    cooldown,
                    shape,
                    hasAmmo,
                    trackable.Category));
            }
        }

        // Clean up tracked projectile if it has been destroyed.
        if (comp.TrackedGuidedProjectile != null && !Exists(comp.TrackedGuidedProjectile.Value))
            comp.TrackedGuidedProjectile = null;

        var trackedNet = comp.TrackedGuidedProjectile.HasValue
            ? GetNetEntity(comp.TrackedGuidedProjectile.Value)
            : (NetEntity?)null;

        _ui.SetUiState(uid, GunneryConsoleUiKey.Key,
            new GunneryConsoleBoundUserInterfaceState(navState, dockingPortStates, cannons, trackedNet));
    }

    #endregion

    #region Helpers

    private bool DetectHasAmmo(EntityUid gun)
    {
        if (TryComp<BatteryAmmoProviderComponent>(gun, out var battery))
            return battery.Shots > 0;

        if (TryComp<BallisticAmmoProviderComponent>(gun, out var ballistic))
            return ballistic.Count > 0;

        if (HasComp<MagazineAmmoProviderComponent>(gun))
        {
            var magazine = _itemSlots.GetItemOrNull(gun, "gun_magazine");
            return magazine != null && (!TryComp<BallisticAmmoProviderComponent>(magazine.Value, out var magBallistic) || magBallistic.Count > 0);
        }

        return true;
    }

    private EntityUid? FindControlledProjectile(EntityUid consoleUid)
    {
        var query = AllEntityQuery<GuidedProjectileComponent>();
        while (query.MoveNext(out var uid, out var guided))
        {
            if (guided.Controller == consoleUid)
                return uid;
        }

        return null;
    }

    #endregion
}
