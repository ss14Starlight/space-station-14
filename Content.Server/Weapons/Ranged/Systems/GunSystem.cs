using System.Numerics;
using Content.Server.Cargo.Systems;
using Content.Server.Weapons.Ranged.Components;
using Content.Shared.Cargo;
using Content.Shared.Damage;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Hitscan.Events;
using Content.Shared._Starlight.Computers.RemoteControl;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using Content.Shared.Mech.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Random;
using Content.Shared._Starlight.CCVar;
using Robust.Shared.Configuration;

namespace Content.Server.Weapons.Ranged.Systems;

public sealed partial class GunSystem : SharedGunSystem
{
    [Dependency] private PricingSystem _pricing = default!;
    [Dependency] private SharedMapSystem _map = default!;

#region Starlight
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private INetConfigurationManager _netConfig = default!;

    private bool PredictsHitscans(ICommonSession session)
        => _netConfig.GetClientCVar(session.Channel, StarlightCCVars.HitscanPrediction);
#endregion Starlight

    // Starlight-edit: DamagePitchVariation moved to SharedGunSystem

    [SubscribeLocalEvent] // Starlight-edit: attribute
    private void OnBallisticPrice(Entity<BallisticAmmoProviderComponent> ent, ref PriceCalculationEvent args)
    {
        if (string.IsNullOrEmpty(ent.Comp.Proto) || ent.Comp.UnspawnedCount == 0)
            return;

        if (!ProtoManager.TryIndex<EntityPrototype>(ent.Comp.Proto, out var proto))
        {
            Log.Error($"Unable to find fill prototype for price on {ent.Comp.Proto} on {ToPrettyString(ent)}");
            return;
        }

        // Probably good enough for most.
        var price = _pricing.GetEstimatedPrice(proto);
        args.Price += price * ent.Comp.UnspawnedCount;
    }

    public override void Shoot(Entity<GunComponent> gun, List<(EntityUid? Entity, IShootable Shootable)> ammo,
        EntityCoordinates fromCoordinates, EntityCoordinates toCoordinates, out bool userImpulse, out bool fired, EntityUid? user = null, bool throwItems = false) // Starlight-edit
    {
        fired = false; // Starlight
        userImpulse = true;

        if (user != null)
        {
            var selfEvent = new SelfBeforeGunShotEvent(user.Value, gun, ammo);
            RaiseLocalEvent(user.Value, selfEvent);
            if (selfEvent.Cancelled)
            {
                userImpulse = false;
                return;
            }
        }

        var fromMap = TransformSystem.ToMapCoordinates(fromCoordinates);
        var toMap = TransformSystem.ToMapCoordinates(toCoordinates).Position;
        var mapDirection = GetShotMapDirection(gun, fromMap.Position, toMap); // Starlight-edit
        var angle = mapDirection.ToAngle(); // Starlight-edit

        // If applicable, this ensures the projectile is parented to grid on spawn, instead of the map.
        var fromEnt = MapManager.TryFindGridAt(fromMap, out var gridUid, out _)
            ? TransformSystem.WithEntityId(fromCoordinates, gridUid)
            : new EntityCoordinates(_map.GetMapOrInvalid(fromMap.MapId), fromMap.Position);

        var gunVelocity = Physics.GetMapLinearVelocity(fromEnt);

        // I must be high because this was getting tripped even when true.
        // DebugTools.Assert(direction != Vector2.Zero);
        var shotProjectiles = new List<EntityUid>(ammo.Count);
        var ammoIndex = -1; // Starlight

        foreach (var (ent, shootable) in ammo)
        {
            ammoIndex++; // Starlight
            // pneumatic cannon doesn't shoot bullets it just throws them, ignore ammo handling
            if (throwItems && ent != null)
            {
                ShootOrThrow(ent.Value, mapDirection, gunVelocity, gun, user);
                fired = true; // Starlight
                continue;
            }

            // TODO: Clean this up in a gun refactor at some point - too much copy pasting
            switch (shootable)
            {
                // Cartridge shoots something else
                case CartridgeAmmoComponent cartridge:
                    if (!cartridge.Spent)
                    {
                        var uid = Spawn(cartridge.Prototype, fromEnt);
                        CreateAndFireProjectiles(uid, cartridge);

                        RaiseLocalEvent(ent!.Value, new AmmoShotEvent()
                        {
                            FiredProjectiles = shotProjectiles,
                        });

                        SetCartridgeSpent(ent.Value, cartridge, true);

                        if (cartridge.DeleteOnSpawn)
                            Del(ent.Value);
                        fired = true; // Starlight
                    }
                    else
                    {
                        userImpulse = false;
                        PlayPredictedAudio(gun.Comp.SoundEmpty, gun, user); // Starlight
                    }

                    // Something like ballistic might want to leave it in the container still
                    if (!cartridge.DeleteOnSpawn && !Containers.IsEntityInContainer(ent!.Value) && !gun.Comp.Pump)
                        EjectCartridge(ent!.Value, angle, user: user); // Starlight-edit: predicted sound

                    Dirty(ent!.Value, cartridge);
                    break;
                // Ammo shoots itself
                case AmmoComponent newAmmo:
                    if (ent == null)
                        break;
                    CreateAndFireProjectiles(ent.Value, newAmmo);

                    fired = true; // Starlight
                    break;
                case HitscanAmmoComponent:
                    if (ent == null)
                        break;

                    var hitscanEv = new HitscanTraceEvent
                    {
                        FromCoordinates = fromCoordinates,
                        ToCoordinates = toCoordinates, // Starlight-edit
                        ShotDirection = mapDirection.Normalized(),
                        Gun = gun,
                        Shooter = user,
                        Target = gun.Comp.Target,
                        PredictionSeed = GetHitscanSeed(gun, ammoIndex, 0), // Starlight
                    };
                    RaiseLocalEvent(ent.Value, ref hitscanEv);

                    Del(ent);

                    PlayPredictedAudio(gun.Comp.SoundGunshotModified, gun, user); // Starlight
                    fired = true; // Starlight
                    break;
                default:
                    throw new ArgumentOutOfRangeException($"This type of ammo is unsupported! {shootable}"); // Starlight-edit: exception message
            }
        }

        RaiseLocalEvent(gun, new AmmoShotEvent()
        {
            FiredProjectiles = shotProjectiles,
            Shooter = user, //starlight
        });

        void CreateAndFireProjectiles(EntityUid ammoEnt, AmmoComponent ammoComp)
        {
            // Startlight-edit: start
            var isMountedShooter = TryGetMechShooter(user, out _) || RideVehicles.GetRideVehicle(user) != null; // Starlight
            const float MechMuzzleOffset = 0.8f;

            EntityCoordinates SpawnFrom(Angle angle)
            {
                if (!isMountedShooter) // Starlight
                    return fromEnt;

                var localAngle = angle;
                if (TryComp(fromEnt.EntityId, out TransformComponent? anchorXform))
                {
                    var anchorRot = _transform.GetWorldRotation(anchorXform);
                    localAngle -= anchorRot;
                }

                var dir = localAngle.ToVec().Normalized();
                return fromEnt.Offset(dir * MechMuzzleOffset);
            }
            // Startlight-edit: end
            if (TryComp<ProjectileSpreadComponent>(ammoEnt, out var ammoSpreadComp))
            {
                // Starlight-edit: the pattern follows recoil/movement spread and every pellet deviates randomly
                var angles = GetPelletAngles(gun, ammoSpreadComp, mapDirection.ToAngle(), ammoIndex);
                // Startlight-edit: start
                if (isMountedShooter) // Starlight
                {
                    var spawn = SpawnFrom(angles[0]);
                    _transform.SetCoordinates(ammoEnt, Transform(ammoEnt), spawn);
                }
                // Startlight-edit: end
                ShootOrThrow(ammoEnt, angles[0].ToVec(), gunVelocity, gun, user, GetHitscanSeed(gun, ammoIndex, 0)); // Starlight-edit
                shotProjectiles.Add(ammoEnt);

                for (var i = 1; i < ammoSpreadComp.Count; i++)
                {
                    // Startlight-edit: start
                    var spawn = isMountedShooter ? SpawnFrom(angles[i]) : fromEnt; // Starlight
                    var newuid = Spawn(ammoSpreadComp.Proto, spawn);
                    // Startlight-edit: end
                    ShootOrThrow(newuid, angles[i].ToVec(), gunVelocity, gun, user, GetHitscanSeed(gun, ammoIndex, i)); // Starlight-edit
                    shotProjectiles.Add(newuid);
                }
            }
            else
            {
                // Startlight-edit: start
                if (isMountedShooter) // Starlight
                {
                    var spawn = SpawnFrom(mapDirection.ToAngle());
                    _transform.SetCoordinates(ammoEnt, Transform(ammoEnt), spawn);
                }
                // Startlight-edit: end
                ShootOrThrow(ammoEnt, mapDirection, gunVelocity, gun, user, GetHitscanSeed(gun, ammoIndex, 0)); // Starlight-edit
                shotProjectiles.Add(ammoEnt);
            }

            MuzzleFlash(gun, ammoComp, mapDirection.ToAngle(), user);
            PlayPredictedAudio(gun.Comp.SoundGunshotModified, gun, user); // Starlight
        }
    }

    private void ShootOrThrow(EntityUid uid, Vector2 mapDirection, Vector2 gunVelocity, Entity<GunComponent> gun, EntityUid? user, int? predictionSeed = null) // Starlight-edit
    {
        if (gun.Comp.Target is { } target && !TerminatingOrDeleted(target))
        {
            var targeted = EnsureComp<TargetedProjectileComponent>(uid);
            targeted.Target = target;
            Dirty(uid, targeted);
        }

        // Starlight start - cartridges can hold hitscans
        if (HasComp<HitscanAmmoComponent>(uid))
        {
            var coordinates = Comp<TransformComponent>(uid).Coordinates;
            var hitscanEv = new HitscanTraceEvent
            {
                FromCoordinates = coordinates,
                ToCoordinates = coordinates.Offset(mapDirection),
                ShotDirection = mapDirection.Normalized(),
                Gun = gun,
                Shooter = user,
                Target = gun.Comp.Target,
                PredictionSeed = predictionSeed,
            };
            RaiseLocalEvent(uid, ref hitscanEv);

            Del(uid);
            return;
        }
        // Starlight end - cartridges can hold hitscans

        // Do a throw
        if (!HasComp<ProjectileComponent>(uid))
        {
            RemoveShootable(uid);
            // TODO: Someone can probably yeet this a billion miles so need to pre-validate input somewhere up the call stack.
            ThrowingSystem.TryThrow(uid, mapDirection, gun.Comp.ProjectileSpeedModified, user);
            return;
        }

        ShootProjectile(uid, mapDirection, gunVelocity, gun, user, gun.Comp.ProjectileSpeedModified);
    }

    // Starlight-start: Fully rework recoil
    //private Angle GetRecoilAngle(TimeSpan curTime, Entity<GunComponent> gun, Angle direction)
    // Starlight-end

    protected override void Popup(string message, EntityUid? uid, EntityUid? user) { }

    protected override void CreateEffect(EntityUid gunUid, MuzzleFlashEvent message, EntityUid? user = null)
    {
        var filter = Filter.Pvs(gunUid, entityManager: EntityManager);

        // Starlight - start
        if (TryComp<ActorComponent>(EntityManager.GetPredictedAudioUser(user), out var actor))
            filter.RemovePlayer(actor.PlayerSession);
        // Starlight - end

        RaiseNetworkEvent(message, filter);
    }

    public override void PlayImpactSound(EntityUid otherEntity, DamageSpecifier? modifiedDamage, SoundSpecifier? weaponSound, bool forceWeaponSound)
    {
        DebugTools.Assert(!Deleted(otherEntity), "Impact sound entity was deleted");

        // Like projectiles and melee,
        // 1. Entity specific sound
        // 2. Ammo's sound
        // 3. Nothing
        // Starlight-edit: the choice moved to SharedGunSystem.GetImpactSound, so the client can predict it
        PlayImpactSound(otherEntity, modifiedDamage, weaponSound, forceWeaponSound, null);
    }

    #region Starlight
    public override void PlayImpactSound(EntityUid otherEntity, DamageSpecifier? modifiedDamage, SoundSpecifier? weaponSound, bool forceWeaponSound, EntityUid? shooter)
    {
        DebugTools.Assert(!Deleted(otherEntity), "Impact sound entity was deleted");

        var sound = GetImpactSound(otherEntity, modifiedDamage, weaponSound, forceWeaponSound, out var variation);
        if (sound == null)
            return;

        var filter = Filter.Pvs(otherEntity, entityManager: EntityManager);

        // Starlight - start
        if (TryComp<ActorComponent>(EntityManager.GetPredictedAudioUser(shooter), out var actor)
            && PredictsHitscans(actor.PlayerSession))
            filter.RemovePlayer(actor.PlayerSession);
        // Starlight - end

        Audio.PlayEntity(sound, filter, otherEntity, true,
            variation ? AudioParams.Default.WithVariation(DamagePitchVariation) : null);
    }
    #endregion
}
