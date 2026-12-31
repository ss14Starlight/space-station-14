using Content.Server.Singularity.Components;
using Content.Server.Singularity.Events;
using Content.Server.Explosion.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.CCVar;
using Content.Shared.Item;
using Content.Shared.Mind.Components;
using Content.Shared.Physics;
using Content.Shared.Respawn;
using Content.Server._Starlight.Singularity.Components;
using Content.Shared.Singularity;
using Content.Shared.Singularity.Components;
using Content.Shared.Singularity.Events;
using Content.Shared.Singularity.EntitySystems;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Controllers;
using Robust.Shared.Physics.Systems;
using Content.Shared.Containers;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using System.Numerics;
using Content.Shared._Starlight.Singularity.Components;

namespace Content.Server._Starlight.Singularity.EntitySystems;

/// <summary>
/// Manages white holes linked to singularities.
/// Map singularities mirror around map origin; generator singularities use the nearest large grid as their orbit anchor.
/// </summary>
public sealed partial class WhiteHoleSystem : VirtualController
{
    private const float MindTransitBluntDamage = 100f;
    private const float WhiteHoleRadiationScale = 3f;
    private const float EntityEjectionChance = 0.5f;
    private static readonly TimeSpan EntityEjectionInterval = TimeSpan.FromMilliseconds(125);
    private const float SingularityWhiteHoleContactDistance = 1.5f;
    private const float SingularityWhiteHoleContactDistanceSquared =
        SingularityWhiteHoleContactDistance * SingularityWhiteHoleContactDistance;
    private const string AnnihilationExplosionType = "MicroBomb";
    private const float AnnihilationIntensitySlope = 1f;
    private const float AnnihilationMaxTileIntensity = 8f;
    private const float AnnihilationMaxExplosionRadius = 26f;
    private const float AnnihilationExplosionPowerScale = 1.3f;
    private const int AnnihilationMaxSingularityLevel = 3;
    private static readonly TimeSpan LinkValidationInterval = TimeSpan.FromSeconds(1);
    private TimeSpan _nextLinkValidation;
    private TimeSpan _nextEntityEjection;

    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private ExplosionSystem _explosions = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedStorageSystem _storage = default!;
    [Dependency] private SharedTransformSystem _transformSystem = default!;
    [Dependency] private EntityManager _entityManager = default!;
    [Dependency] private IRobustRandom _random = default!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Keep linked white holes in position and mirror their singularity's visual level.
        var wholeQuery = EntityQueryEnumerator<WhiteHoleComponent>();
        while (wholeQuery.MoveNext(out var wholeUid, out var hole))
        {
            if (hole.LinkedSingularity is not { Valid: true })
            {
                QueueDel(wholeUid);
                continue;
            }

            var singularityUid = hole.LinkedSingularity.Value;
            if (_entityManager.IsQueuedForDeletion(singularityUid) ||
                !_entityManager.TryGetComponent<TransformComponent>(singularityUid, out _))
            {
                QueueDel(wholeUid);
                continue;
            }

            var singMapCoords = _transformSystem.GetMapCoordinates(singularityUid);
            if (singMapCoords.MapId == MapId.Nullspace)
                continue;

            if (IsWithinContactDistance(wholeUid, singMapCoords))
            {
                DestroyOnContact(singularityUid, wholeUid);
                continue;
            }

            if (TryComp<SingularityComponent>(singularityUid, out var singularity))
            {
                if (TryComp<AppearanceComponent>(wholeUid, out var appearance))
                    _appearance.SetData(wholeUid, SingularityAppearanceKeys.Singularity, singularity.Level, appearance);

                SetWhiteHoleRadiationIntensity(
                    wholeUid,
                    singularity.Level * singularity.RadsPerLevel * WhiteHoleRadiationScale);

                if (TryComp<GravityWellComponent>(wholeUid, out var gravityWell))
                {
                    gravityWell.MaxRange = SharedSingularitySystem.BaseGravityWellRadius * (singularity.Level + 1);
                    gravityWell.BaseRadialAcceleration = -SharedSingularitySystem.BaseGravityWellAcceleration * singularity.Level;
                    gravityWell.BaseTangentialAcceleration = 0f;
                }

                if (HasComp<SingularityDistortionComponent>(wholeUid))
                    RaiseLocalEvent(wholeUid, new SingularityLevelChangedEvent(singularity.Level, singularity.Level, singularity));
            }
        }

        if (_timing.CurTime < _nextLinkValidation)
            return;

        _nextLinkValidation = _timing.CurTime + LinkValidationInterval;
        EnsureAllSingularityPairs();
    }

    /// <inheritdoc/>
    public override void UpdateAfterSolve(bool prediction, float frameTime)
    {
        base.UpdateAfterSolve(prediction, frameTime);

        var wholeQuery = EntityQueryEnumerator<WhiteHoleComponent>();
        while (wholeQuery.MoveNext(out var wholeUid, out var hole))
        {
            if (!hole.FollowSingularity ||
                hole.LinkedSingularity is not { Valid: true } singularityUid ||
                !TryComp<TransformComponent>(singularityUid, out _))
            {
                continue;
            }

            var singMapCoords = _transformSystem.GetMapCoordinates(singularityUid);
            if (singMapCoords.MapId == MapId.Nullspace)
                continue;

            var whiteHolePosition = -singMapCoords.Position;
            if (TryComp<SingularitySpiralComponent>(singularityUid, out var spiral))
            {
                if (spiral.OrbitAnchor is null)
                    continue;

                whiteHolePosition = GetWhiteHolePosition(spiral, singMapCoords.Position);
            }

            _transformSystem.SetMapCoordinates(
                wholeUid,
                new MapCoordinates(whiteHolePosition, singMapCoords.MapId));

            if (IsWithinContactDistance(wholeUid, singMapCoords))
            {
                DestroyOnContact(singularityUid, wholeUid);
            }
        }
    }

    private bool IsWithinContactDistance(EntityUid whiteHole, MapCoordinates singularityCoordinates)
    {
        var whiteHoleCoordinates = _transformSystem.GetMapCoordinates(whiteHole);
        return whiteHoleCoordinates.MapId == singularityCoordinates.MapId &&
            Vector2.DistanceSquared(whiteHoleCoordinates.Position, singularityCoordinates.Position) <=
            SingularityWhiteHoleContactDistanceSquared;
    }

    private void EnsureAllSingularityPairs()
    {
        var singularityQuery = EntityQueryEnumerator<SingularityComponent>();
        while (singularityQuery.MoveNext(out var singularityUid, out var singularity))
        {
            if (_entityManager.IsQueuedForDeletion(singularityUid))
                continue;

            EnsureWhiteHoleForSingularity((singularityUid, singularity));
        }
    }

    /// <summary>
    /// Ensures a white hole exists for this singularity.
    /// </summary>
    public void EnsureWhiteHoleForSingularity(Entity<SingularityComponent?> singularity)
    {
        if (!Resolve(singularity.Owner, ref singularity.Comp))
            return;

        var uid = singularity.Owner;
        if (_entityManager.IsQueuedForDeletion(uid))
            return;

        var singMapCoords = _transformSystem.GetMapCoordinates(uid);
        if (singMapCoords.MapId == MapId.Nullspace)
            return;

        var linkedWhiteHoles = new List<EntityUid>();
        var wholeQuery = EntityQueryEnumerator<WhiteHoleComponent>();
        while (wholeQuery.MoveNext(out var wholeUid, out var hole))
        {
            if (hole.LinkedSingularity == uid)
                linkedWhiteHoles.Add(wholeUid);
        }

        var whiteHolePosition = -singMapCoords.Position;
        if (TryComp<SingularitySpiralComponent>(uid, out var spiral))
        {
            if (spiral.OrbitAnchor is null)
                return;

            whiteHolePosition = GetWhiteHolePosition(spiral, singMapCoords.Position);
        }

        var whiteHoleCoords = new MapCoordinates(whiteHolePosition, singMapCoords.MapId);

        EntityUid whiteHole;
        if (linkedWhiteHoles.Count == 0)
        {
            whiteHole = Spawn("WhiteHole", whiteHoleCoords);

            // Link them together
            if (TryComp<WhiteHoleComponent>(whiteHole, out var hole))
            {
                hole.LinkedSingularity = uid;
                hole.FollowSingularity = true;
            }
        }
        else
        {
            whiteHole = linkedWhiteHoles[0];

            if (TryComp<WhiteHoleComponent>(whiteHole, out var hole))
                hole.LinkedSingularity = uid;

            for (var i = 1; i < linkedWhiteHoles.Count; i++)
            {
                QueueDel(linkedWhiteHoles[i]);
            }
        }

        if (TryComp<WhiteHoleComponent>(whiteHole, out var link))
        {
            if (link.FollowSingularity)
                _transformSystem.SetMapCoordinates(whiteHole, whiteHoleCoords);
        }

        var singularityComponent = singularity.Comp!;
        if (TryComp<AppearanceComponent>(whiteHole, out var appearance))
            _appearance.SetData(whiteHole, SingularityAppearanceKeys.Singularity, singularityComponent.Level, appearance);

        SetWhiteHoleRadiationIntensity(
            whiteHole,
            singularityComponent.Level * singularityComponent.RadsPerLevel * WhiteHoleRadiationScale);

        if (TryComp<GravityWellComponent>(whiteHole, out var gravityWell))
        {
            gravityWell.MaxRange = SharedSingularitySystem.BaseGravityWellRadius * (singularityComponent.Level + 1);
            gravityWell.BaseRadialAcceleration = -SharedSingularitySystem.BaseGravityWellAcceleration * singularityComponent.Level;
            gravityWell.BaseTangentialAcceleration = 0f;
        }

        if (HasComp<SingularityDistortionComponent>(whiteHole))
            RaiseLocalEvent(
                whiteHole,
                new SingularityLevelChangedEvent(
                    singularityComponent.Level,
                    singularityComponent.Level,
                    singularityComponent));
    }

    private static Vector2 GetWhiteHolePosition(SingularitySpiralComponent spiral, Vector2 singularityPosition)
    {
        var orbitAnchor = spiral.OrbitAnchor!.Value;
        var orbitOffset = singularityPosition - orbitAnchor;
        var orbitRadius = orbitOffset.Length();
        var orbitDirection = orbitRadius > 0.0001f
            ? orbitOffset / orbitRadius
            : spiral.OrbitDirection;

        if (spiral.InitialOrbitRadius is not { } initialRadius || initialRadius <= 0.0001f)
        {
            if (orbitRadius > 0.0001f)
            {
                spiral.InitialOrbitRadius = orbitRadius;
                spiral.WhiteHoleDistanceReferenceRadius ??= orbitRadius;
            }

            return orbitAnchor - orbitDirection * spiral.WhiteHoleOrbitRadius;
        }

        var distanceReferenceRadius =
            spiral.WhiteHoleDistanceReferenceRadius is { } referenceRadius &&
            referenceRadius > 0.0001f
                ? referenceRadius
                : initialRadius;
        spiral.WhiteHoleDistanceReferenceRadius ??= distanceReferenceRadius;

        return orbitAnchor - (orbitOffset * (spiral.WhiteHoleOrbitRadius / distanceReferenceRadius));
    }

    /// <summary>
    /// Cleans up the white hole when it's deleted.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnWhiteHoleShutdown(EntityUid uid, WhiteHoleComponent component, ComponentShutdown args)
    {
        // White hole cleanup
    }

    [SubscribeLocalEvent]
    private void OnWhiteHoleCollide(EntityUid uid, WhiteHoleComponent component, ref StartCollideEvent args)
    {
        if (!HasComp<SingularityComponent>(args.OtherEntity))
            return;

        DestroyOnContact(args.OtherEntity, uid);
    }

    [SubscribeLocalEvent]
    private void OnWhiteHoleAttemptConsumed(
        EntityUid uid,
        WhiteHoleComponent component,
        ref EventHorizonAttemptConsumeEntityEvent args)
    {
        if (!HasComp<SingularityComponent>(args.EventHorizonUid))
            return;

        args.Cancelled = true;
        DestroyOnContact(args.EventHorizonUid, uid);
    }

    [SubscribeLocalEvent]
    private void OnSingularityCollide(EntityUid uid, SingularityComponent component, ref StartCollideEvent args)
    {
        if (!HasComp<WhiteHoleComponent>(args.OtherEntity))
            return;

        DestroyOnContact(uid, args.OtherEntity);
    }

    private void DestroyOnContact(EntityUid singularity, EntityUid whiteHole)
    {
        if (_entityManager.IsQueuedForDeletion(singularity) ||
            _entityManager.IsQueuedForDeletion(whiteHole) ||
            !TryComp<SingularityComponent>(singularity, out var singularityComponent))
        {
            return;
        }

        QueueAnnihilationExplosion(singularity, singularityComponent.Level);
        QueueDel(singularity);
        QueueDel(whiteHole);
    }

    private void QueueAnnihilationExplosion(EntityUid singularity, byte level)
    {
        var totalIntensity = GetAnnihilationIntensity(level);
        if (totalIntensity <= 0f)
            return;

        _explosions.QueueExplosion(
            singularity,
            AnnihilationExplosionType,
            totalIntensity,
            AnnihilationIntensitySlope,
            AnnihilationMaxTileIntensity,
            canCreateVacuum: false);
    }

    internal float GetAnnihilationIntensity(byte level)
    {
        var configuredMaxExplosionIntensity = _cfg.GetCVar(CCVars.AtmosTankFragment);

        if (level == 0 || !float.IsFinite(configuredMaxExplosionIntensity))
            return 0f;

        var maxExplosionIntensity = _explosions.RadiusToIntensity(
            AnnihilationMaxExplosionRadius,
            AnnihilationIntensitySlope,
            AnnihilationMaxTileIntensity);
        if (configuredMaxExplosionIntensity > 0f)
            maxExplosionIntensity = Math.Min(maxExplosionIntensity, configuredMaxExplosionIntensity);

        var levelScale = Math.Clamp((float) level / AnnihilationMaxSingularityLevel, 0f, 1f);
        return maxExplosionIntensity * levelScale * AnnihilationExplosionPowerScale;
    }

    /// <summary>
    /// Ejects consumed entities from the white hole.
    /// </summary>
    public void EjectConsumedEntity(Entity<SingularityComponent?> singularity, EntityUid consumedEntity)
    {
        if (!Resolve(singularity.Owner, ref singularity.Comp))
            return;

        var singularityUid = singularity.Owner;
        if (HasComp<SpecialRespawnComponent>(consumedEntity) ||
            HasComp<MindContainerComponent>(consumedEntity) ||
            !HasComp<ItemComponent>(consumedEntity) ||
            Transform(consumedEntity).Anchored)
            return;

        if (!TryGetLinkedWhiteHole(singularityUid, out var wholeUid))
            return;

        // Spawn the consumed entity at the white hole location
        var wholeXform = Transform(wholeUid);

        // Recreate the entity at the white hole position
        var prototype = _entityManager.GetComponent<MetaDataComponent>(consumedEntity).EntityPrototype?.ID;
        if (prototype == null ||
            !_random.Prob(EntityEjectionChance) ||
            _timing.CurTime < _nextEntityEjection)
            return;

        _nextEntityEjection = _timing.CurTime + EntityEjectionInterval;
        var ejected = SpawnAtPosition(prototype, wholeXform.Coordinates);
        CopyEjectedEntityState(consumedEntity, ejected);

        // Apply outward velocity from the white hole
        if (TryComp<PhysicsComponent>(ejected, out var physics))
        {
            var hole = Comp<WhiteHoleComponent>(wholeUid);
            var wholePosition = _transformSystem.GetWorldPosition(wholeUid);
            var singularityPosition = _transformSystem.GetWorldPosition(singularityUid);
            var direction = GetEjectDirection(wholePosition - singularityPosition);

            var velocity = direction * hole.EjectSpeed;
            _physics.SetLinearVelocity(ejected, velocity, body: physics);
        }
    }

    private void CopyEjectedEntityState(EntityUid source, EntityUid target)
    {
        var sourceComponents = new List<IComponent>();
        foreach (var component in _entityManager.GetComponents(source))
        {
            if (component is MetaDataComponent or TransformComponent or ContainerManagerComponent
                or ContainerFillComponent or EntityTableContainerFillComponent) // Ensuring we don't run the fill components again
                continue;

            if (component is StorageComponent storage)
            {
                _storage.CopyComponent((source, storage), target);
                continue;
            }

            sourceComponents.Add(component);
        }

        _entityManager.CopyComponents(source, target, sourceComponents: sourceComponents.ToArray());
    }

    /// <summary>
    /// Sends a mind-bearing entity through the linked white hole instead of deleting it.
    /// </summary>
    public bool TrySendMindEntityToLinkedWhiteHole(Entity<SingularityComponent?> singularity, EntityUid entity)
    {
        if (!Resolve(singularity.Owner, ref singularity.Comp) ||
            !HasComp<MindContainerComponent>(entity))
            return false;

        var singularityUid = singularity.Owner;
        if (!TryGetLinkedWhiteHole(singularityUid, out var wholeUid))
            return false;

        var wholeXform = Transform(wholeUid);
        _transformSystem.AttachToGridOrMap(entity);
        _transformSystem.SetCoordinates(entity, wholeXform.Coordinates);

        if (TryComp<PhysicsComponent>(entity, out var physics))
        {
            var hole = Comp<WhiteHoleComponent>(wholeUid);
            var wholePosition = _transformSystem.GetWorldPosition(wholeUid);
            var singularityPosition = _transformSystem.GetWorldPosition(singularityUid);
            var direction = GetEjectDirection(wholePosition - singularityPosition);

            _physics.SetLinearVelocity(entity, direction * hole.EjectSpeed, body: physics);
        }

        var damage = new DamageSpecifier();
        damage.DamageDict["Blunt"] = MindTransitBluntDamage;
        _damageable.TryChangeDamage(entity, damage, ignoreResistances: true);
        return true;
    }

    private static Vector2 GetEjectDirection(Vector2 displacement)
    {
        var length = displacement.Length();
        if (!float.IsFinite(length) || length <= 0f)
            return Vector2.UnitX;

        return displacement / length;
    }

    private bool TryGetLinkedWhiteHole(EntityUid singularityUid, out EntityUid wholeUid)
    {
        var wholeQuery = EntityQueryEnumerator<WhiteHoleComponent>();
        while (wholeQuery.MoveNext(out var uid, out var hole))
        {
            if (hole.LinkedSingularity == singularityUid)
            {
                wholeUid = uid;
                return true;
            }
        }

        wholeUid = EntityUid.Invalid;
        return false;
    }
}
