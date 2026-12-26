using System.Numerics;
using Content.Server.Atmos.EntitySystems;
using Content.Shared._Starlight.FireDragon;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.Projectiles;
using Content.Shared.Trigger;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.FireDragon;

/// <summary>
/// Propagates dragon attacks on their grids and applies contact damage on the server.
/// </summary>
public sealed partial class DragonFireSystem : EntitySystem
{
    private const float HalfTile = 0.5f;
    private const float ExistingFireSearchRadius = 0.1f;
    private const float MinimumTileSpacing = 0.01f;

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private NpcFactionSystem _factions = default!;
    [Dependency] private OccluderSystem _occluder = default!;

    // A player's fixture can intersect several burning tiles. Share the contact
    // cooldown across tiles, including flames spawned at different times.
    private readonly Dictionary<EntityUid, TimeSpan> _nextContactDamage = [];
    private readonly List<EntityUid> _expiredContacts = [];

    // Contact damage can trigger events that spawn fire, so the lookup buffers
    // must remain separate while the contact targets are being enumerated.
    private readonly HashSet<Entity<MobStateComponent>> _contactTargets = [];
    private readonly HashSet<Entity<DragonGroundFireComponent>> _nearbyFireEntities = [];

    /// <summary>
    /// The first contact check runs immediately, including for a short-lived slam.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnFireInit(Entity<DragonGroundFireComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.ExpiresAt = _timing.CurTime + ent.Comp.Lifetime;
        ent.Comp.NextDamage = _timing.CurTime;
    }

    [SubscribeLocalEvent]
    private void OnExtinguished(Entity<DragonGroundFireComponent> ent, ref ExtinguishedEvent args) => QueueDel(ent);

    /// <summary>
    /// An extinguishing reagent can reach a patch even when it has no atmospheric fire stacks.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnExtinguish(Entity<DragonGroundFireComponent> ent, ref ExtinguishEvent args)
    {
        if (args.FireStacksAdjustment < 0)
            QueueDel(ent);
    }

    /// <summary>
    /// Let Ancient Flame pass through allies without triggering the impact.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnPreventCollide(Entity<AncientFlameProjectileComponent> ent, ref PreventCollideEvent args)
    {
        if (_factions.IsEntityFriendly(ent.Owner, args.OtherEntity))
            args.Cancelled = true;
    }

    /// <summary>
    /// Only the first trigger spreads fire to visible tiles around the impact.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnImpact(Entity<AncientFlameProjectileComponent> ent, ref TriggerEvent args)
    {
        if (ent.Comp.Impacted || !TryComp<ProjectileComponent>(ent, out var projectile))
            return;

        ent.Comp.Impacted = true;
        var origin = _transform.GetMapCoordinates(ent);
        if (!_map.TryFindGridAt(origin, out var gridUid, out var grid))
            return;

        foreach (var tile in _map.GetTilesIntersecting(gridUid, grid,
                    new Circle(origin.Position, ent.Comp.ImpactFireRadius), false))
        {
            var center = _map.GridTileToWorld(gridUid, grid, tile.GridIndices);
            if (_occluder.InRangeUnoccluded(origin, center, 0f, ignoreTouching: false))
                SpawnFire(gridUid, grid, tile.GridIndices, ent, projectile.Shooter, ent.Comp.GroundFirePrototype);
        }
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var now = _timing.CurTime;
        RemoveExpiredContactCooldowns(now);
        UpdateGroundFires(now);
        UpdateProjectileTrails(now);
        UpdateFireWaves(now);
    }

    /// <summary>
    /// Bound the shared contact cache to targets hit within the last damage interval.
    /// </summary>
    private void RemoveExpiredContactCooldowns(TimeSpan now)
    {
        _expiredContacts.Clear();
        foreach (var (target, nextDamage) in _nextContactDamage)
        {
            if (nextDamage <= now || !Exists(target))
                _expiredContacts.Add(target);
        }

        foreach (var target in _expiredContacts)
            _nextContactDamage.Remove(target);
    }

    /// <summary>
    /// Check only exposed mobs and retire expired patches before they can deal a final tick.
    /// </summary>
    private void UpdateGroundFires(TimeSpan now)
    {
        var fires = EntityQueryEnumerator<DragonGroundFireComponent, TransformComponent>();
        while (fires.MoveNext(out var uid, out var fire, out var xform))
        {
            if (EntityManager.IsQueuedForDeletion(uid))
                continue;

            if (now >= fire.ExpiresAt)
            {
                QueueDel(uid);
                continue;
            }

            if (now < fire.NextDamage)
                continue;

            fire.NextDamage = now + fire.DamageInterval;
            var center = _transform.GetMapCoordinates(uid, xform);
            _contactTargets.Clear();
            _lookup.GetEntitiesInRange(center.MapId, center.Position, fire.ContactRange, _contactTargets, LookupFlags.Uncontained);
            foreach (var target in _contactTargets)
                ApplyContactDamage((uid, fire), target, center, now);
        }
    }

    /// <summary>
    /// A fixture can overlap a flame around a corner. Require a clear ray to the mob before damaging or igniting it.
    /// </summary>
    private void ApplyContactDamage(Entity<DragonGroundFireComponent> ent, EntityUid target, MapCoordinates origin, TimeSpan now)
    {
        if (TerminatingOrDeleted(target) || EntityManager.IsQueuedForDeletion(target)
            || (_nextContactDamage.TryGetValue(target, out var nextDamage) && now < nextDamage)
            || HasComp<FireDragonComponent>(target)
            || _factions.IsEntityFriendly(ent.Owner, target)
            || !_occluder.InRangeUnoccluded(origin, _transform.GetMapCoordinates(target), 0f, ignoreTouching: false))
            return;

        _nextContactDamage[target] = now + ent.Comp.DamageInterval;
        var source = ent.Comp.Source is { } uid && !TerminatingOrDeleted(uid) && !EntityManager.IsQueuedForDeletion(uid)
            ? ent.Comp.Source
            : null;
        _damage.TryChangeDamage(target, ent.Comp.Damage, origin: source);

        if (TerminatingOrDeleted(target) || EntityManager.IsQueuedForDeletion(target)
            || !TryComp<FlammableComponent>(target, out var flammable))
            return;

        _flammable.AdjustFireStacks(target, ent.Comp.FireStacks, flammable);
        _flammable.Ignite(target, ent, flammable, ignitionSourceUser: source);
    }

    /// <summary>
    /// Interpolate between samples on the same map, with bounded work after a long frame.
    /// </summary>
    private void UpdateProjectileTrails(TimeSpan now)
    {
        var projectiles = EntityQueryEnumerator<AncientFlameProjectileComponent, ProjectileComponent, TransformComponent>();
        while (projectiles.MoveNext(out var uid, out var trail, out var projectile, out var xform))
        {
            if (trail.Impacted || now < trail.NextTrail || EntityManager.IsQueuedForDeletion(uid))
                continue;

            trail.NextTrail = now + trail.TrailInterval;
            var position = _transform.GetMapCoordinates(uid, xform);
            var previous = trail.LastPosition is { } last && last.MapId == position.MapId ? last : position;
            var spacing = Math.Max(trail.TrailSampleSpacing, MinimumTileSpacing);
            var samples = Math.Clamp(
                (int) MathF.Ceiling(Vector2.Distance(previous.Position, position.Position) / spacing),
                1,
                Math.Max(1, trail.MaxTrailSamples));
            for (var i = 1; i <= samples; i++)
            {
                var coords = new MapCoordinates(Vector2.Lerp(previous.Position, position.Position, (float) i / samples), position.MapId);
                SpawnTrailTile((uid, trail), projectile.Shooter, coords);
            }
            trail.LastPosition = position;
        }
    }

    /// <summary>
    /// Each projectile can light a given grid tile only once.
    /// </summary>
    private void SpawnTrailTile(Entity<AncientFlameProjectileComponent> trail, EntityUid? source, MapCoordinates coords)
    {
        if (!_map.TryFindGridAt(coords, out var gridUid, out var grid))
            return;

        var tile = _map.CoordinatesToTile(gridUid, grid, coords);
        if (!trail.Comp.BurnedTiles.Add((gridUid, tile)))
            return;

        var center = _map.GridTileToWorld(gridUid, grid, tile);
        if (_occluder.InRangeUnoccluded(coords, center, 0f, ignoreTouching: false))
            SpawnFire(gridUid, grid, tile, trail, source, trail.Comp.GroundFirePrototype);
    }

    /// <summary>
    /// Advance the front relative to its original grid, even if the dragon moves away.
    /// </summary>
    private void UpdateFireWaves(TimeSpan now)
    {
        var waves = EntityQueryEnumerator<DragonFireWaveComponent>();
        while (waves.MoveNext(out var uid, out var wave))
        {
            if (now < wave.NextStep || EntityManager.IsQueuedForDeletion(uid))
                continue;

            if (!TryComp<MapGridComponent>(wave.Grid, out var grid) || IsWaveFinished(wave))
            {
                QueueDel(uid);
                continue;
            }

            if (wave.Rings)
            {
                var origin = _map.GridTileToWorld(wave.Grid, grid, wave.Origin);
                AdvanceRingWave((uid, wave), grid, origin, now);
                continue;
            }

            var breathOrigin = _transform.ToMapCoordinates(new EntityCoordinates(wave.Grid, wave.BreathOrigin));
            AdvanceBreathWave((uid, wave), grid, breathOrigin, now);
        }
    }

    /// <summary>
    /// Slam advances by whole rings while breath travels in fractions of a tile.
    /// </summary>
    private static bool IsWaveFinished(DragonFireWaveComponent wave) =>
        wave.Rings ? wave.Step >= wave.Length : wave.Distance >= wave.Length;

    /// <summary>
    /// Only the perimeter of each square belongs to the new slam ring.
    /// </summary>
    private void AdvanceRingWave(Entity<DragonFireWaveComponent> ent, MapGridComponent grid, MapCoordinates origin, TimeSpan now)
    {
        var wave = ent.Comp;
        wave.Step++;
        for (var x = -wave.Step; x <= wave.Step; x++)
        for (var y = -wave.Step; y <= wave.Step; y++)
        {
            if (Math.Abs(x) != wave.Step && Math.Abs(y) != wave.Step)
                continue;

            var tile = wave.Origin + new Vector2i(x, y);
            var center = _map.GridTileToWorld(wave.Grid, grid, tile);
            if (_occluder.InRangeUnoccluded(origin, center, 0f, ignoreTouching: false))
                SpawnFire(wave.Grid, grid, tile, ent, wave.Source, wave.GroundFirePrototype, wave.GroundFireLifetimeOverride);
        }

        wave.NextStep = now + wave.Interval;
    }

    /// <summary>
    /// Advance in fractions of a tile while retaining the original aim angle.
    /// </summary>
    private void AdvanceBreathWave(Entity<DragonFireWaveComponent> ent, MapGridComponent grid, MapCoordinates origin, TimeSpan now)
    {
        var wave = ent.Comp;
        var stepDistance = Math.Clamp(wave.BreathStepDistance, MinimumTileSpacing, 1f);
        wave.Distance = Math.Min(wave.Length, wave.Distance + stepDistance);
        var front = wave.Distance + HalfTile;
        var side = new Vector2(-wave.Forward.Y, wave.Forward.X);
        var halfWidth = (wave.Width - 1) / 2f;
        // Keep the flame centers on the aim vector instead of snapping shallow angles to tile centers.
        while (wave.Step < wave.Length && (wave.Step + 1) <= front)
        {
            wave.Step++;
            for (var column = 0; column < wave.Width; column++)
            {
                var offset = (wave.Forward * wave.Step) + (side * (column - halfWidth));
                var coords = new EntityCoordinates(wave.Grid, wave.BreathOrigin + (offset * grid.TileSize));
                if (_occluder.InRangeUnoccluded(origin, _transform.ToMapCoordinates(coords), 0f, ignoreTouching: false))
                    SpawnFire(wave.Grid, grid, coords, ent, wave.Source, wave.GroundFirePrototype);
            }
        }

        wave.NextStep = now + (wave.Interval * stepDistance);
    }

    private void SpawnFire(EntityUid gridUid, MapGridComponent grid, Vector2i tile, EntityUid attack, EntityUid? source,
        EntProtoId prototype, TimeSpan? lifetimeOverride = null) =>
        SpawnFire(gridUid, grid, _map.GridTileToLocal(gridUid, grid, tile), attack, source, prototype, lifetimeOverride);

    /// <summary>
    /// Refresh only live patches on this grid. Copy allegiance from the attack
    /// so late flames still protect the original allies after the dragon is gone.
    /// </summary>
    private void SpawnFire(EntityUid gridUid, MapGridComponent grid, EntityCoordinates coords, EntityUid attack, EntityUid? source,
        EntProtoId prototype, TimeSpan? lifetimeOverride = null)
    {
        var tile = _map.CoordinatesToTile(gridUid, grid, coords);
        if (_map.GetTileRef(gridUid, grid, tile).Tile.IsEmpty)
            return;

        _nearbyFireEntities.Clear();
        _lookup.GetEntitiesInRange(coords, ExistingFireSearchRadius, _nearbyFireEntities, LookupFlags.Uncontained);
        foreach (var (existing, fire) in _nearbyFireEntities)
        {
            if (EntityManager.IsQueuedForDeletion(existing) || fire.ExpiresAt <= _timing.CurTime
                || Transform(existing).GridUid != gridUid)
                continue;

            var expiresAt = _timing.CurTime + (lifetimeOverride ?? fire.Lifetime);
            if (expiresAt > fire.ExpiresAt)
                fire.ExpiresAt = expiresAt;

            return;
        }

        var uid = SpawnAttachedTo(prototype, coords);
        var newFire = Comp<DragonGroundFireComponent>(uid);
        newFire.Source = source;
        _factions.Up(attack, uid);

        // Keep the nominal lifetime for later breath or projectile refreshes.
        if (lifetimeOverride is { } lifetime)
            newFire.ExpiresAt = _timing.CurTime + lifetime;
    }
}
