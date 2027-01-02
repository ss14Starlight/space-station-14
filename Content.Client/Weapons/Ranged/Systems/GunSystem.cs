using System.Numerics;
using Content.Client.Animations;
using Content.Client.Gameplay;
using Content.Client.Items;
using Content.Client.Weapons.Ranged.Components;
using Content.Shared.Camera;
using Content.Shared.CCVar;
using Content.Shared._Starlight.Computers.RemoteControl;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Client.State;
using Robust.Shared.Animations;
using Robust.Shared.Audio;
using Robust.Shared.Configuration;
using Robust.Shared.Input;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using SharedGunSystem = Content.Shared.Weapons.Ranged.Systems.SharedGunSystem;
using TimedDespawnComponent = Robust.Shared.Spawners.TimedDespawnComponent;
using Content.Client.DisplacementMap;
using Content.Shared._Starlight.Effects;
using Content.Shared._Starlight.Utility;
using Content.Shared._Starlight.CCVar;
using Robust.Shared.Timing;
using Robust.Shared.Random;
using Content.Shared._Starlight.Combat.Ranged.Pierce;
using Content.Shared._Starlight.Weapons.Hitscan.Events;
using Content.Shared.Mobs.Components;

namespace Content.Client.Weapons.Ranged.Systems;

// There've been so many radical changes here that you can basically consider the entire file as being under the Starlight folder now.
public sealed partial class GunSystem : SharedGunSystem
{
    [Dependency] private IEyeManager _eyeManager = default!;
    [Dependency] private IInputManager _inputManager = default!;
    [Dependency] private InputSystem _inputSystem = default!;
    [Dependency] private IOverlayManager _overlayManager = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IStateManager _state = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private AnimationPlayerSystem _animPlayer = default!;
    [Dependency] private SharedCameraRecoilSystem _recoil = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    #region Starlight
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private DisplacementMapSystem _displacement = default!;
    [Dependency] private IRobustRandom _random = default!;

    public static readonly EntProtoId HitscanProto = "HitscanEffect";
    public const string ImpactProto = "ImpactEffect";
    public const string BulletHoleProto = "BulletHoleEffect";
    public const string SparksProto = "ImpactSparksEffect";
    private DisplacementEffect _displacementEffect = null!;
    private static readonly ProtoId<DisplacementEffect> _displacementEffectId = "ImpactDisplacement";
    private bool _tracesEnabled = true;
    private bool _holesEnabled = true;
    private bool _sparksEnabled = true;
    public override void Shutdown()
    {
        base.Shutdown();
        _cfg.UnsubValueChanged(StarlightCCVars.TracesEnabled, OnTracesEnabledChanged);
        _cfg.UnsubValueChanged(StarlightCCVars.HolesEnabled, OnHolesEnabledChanged);
        _cfg.UnsubValueChanged(StarlightCCVars.SparksEnabled, OnSparksEnabledChanged);
    }
    private void OnTracesEnabledChanged(bool tracesEnabled)
        => _tracesEnabled = tracesEnabled;

    private void OnHolesEnabledChanged(bool holesEnabled)
        => _holesEnabled = holesEnabled;

    private void OnSparksEnabledChanged(bool sparksEnabled)
        => _sparksEnabled = sparksEnabled;

    #endregion Starlight

    public bool SpreadOverlay
    {
        get;
        set
        {
            if (field == value)
                return;

            field = value;

            if (field)
            {
                _overlayManager.AddOverlay(new GunSpreadOverlay(
                    EntityManager,
                    _eyeManager,
                    Timing,
                    _inputManager,
                    _player,
                    this,
                    TransformSystem));
            }
            else
            {
                _overlayManager.RemoveOverlay<GunSpreadOverlay>();
            }
        }
    }

    public override void Initialize()
    {
        base.Initialize();
        // Starlight-start
        _cfg.OnValueChanged(StarlightCCVars.TracesEnabled, OnTracesEnabledChanged, true);
        _cfg.OnValueChanged(StarlightCCVars.HolesEnabled, OnHolesEnabledChanged, true);
        _cfg.OnValueChanged(StarlightCCVars.SparksEnabled, OnSparksEnabledChanged, true);
        InitializePrediction();
        // Starlight-end

        UpdatesOutsidePrediction = true;
        _displacementEffect = _proto.Index(_displacementEffectId);
    }

    [EventSubscription]
    private void OnMuzzleFlash(MuzzleFlashEvent args)
    {
        var gunUid = GetEntity(args.Uid);

        CreateEffect(gunUid, args, gunUid);
    }

    [SubscribeNetworkEvent]
    private void OnHitscan(HitscanEvent ev)
    {
        var delay = 0f;
        // Starlight-start: Prediction
        var first = TryConsumePredictedHitscan(ev);

        if (first == 0 && IsOwnPredictedShot(ev))
            PlayPredictedImpactSound(ev);
        for (var i = first; i < ev.Traces.Count; i++)
            delay = FireEffect(ev, delay, ev.Traces[i]);
        // Starlight-end
    }

    private float FireEffect(HitscanEvent visuals, float delay, HitscanTrace trace, PredictedHitscanEffects? predicted = null) // Starlight-edit
    {
        _recordingEffects = predicted; // Starlight
        //The real bullet speed is so high that the bullet isn’t visible at all. So, let's slow it down 5x.
        var length = trace.Distance / (visuals.Speed / 5000);
        if (trace.MuzzleCoordinates is { } muzzleCoordinates)
        {
            if (visuals.MuzzleFlash is { } mozzle && (_tracesEnabled || visuals.Bullet is null))
                RenderFlash(muzzleCoordinates, trace.Angle, mozzle, 1f, false, false, length, delay);

            if (visuals.Bullet is { } bullet)
                RenderBullet(muzzleCoordinates, trace.Angle, bullet, trace.Distance - 1.5f, length, delay);
        }
        if (visuals.TravelFlash is { } travel && trace.TravelCoordinates is { } travelCoordinates && (_tracesEnabled || visuals.Bullet is null))
            RenderFlash(travelCoordinates, trace.Angle, travel, trace.Distance - 1.5f, true, false, length, delay);
        delay += length;
        _recordingEffects = null; // Starlight

        if ((visuals.ImpactFlash is not null || trace.ImpactedEnt is not null) && (_tracesEnabled || visuals.Bullet is null))
            Timer.Spawn((int)delay, () =>
            {
                // Starlight-start - the server corrected this prediction before it landed
                if (predicted?.Cancelled == true)
                    return;

                _recordingEffects = predicted;
                // Starlight-end
                if (visuals.ImpactFlash is { } impact)
                    RenderFlash(trace.ImpactCoordinates, trace.Angle, impact, 1f, false, true, length, delay);

                if (trace.ImpactedEnt is { } netEnt && GetEntity(netEnt) is EntityUid ent)
                    RenderDisplacements(GetCoordinates(trace.ImpactCoordinates), trace.Angle, ent);
                _recordingEffects = null; // Starlight
            });
        return delay;
    }

    private void RenderDisplacements(EntityCoordinates coords, Angle angle, EntityUid target)
    {
        if (!TryComp<SpriteComponent>(target, out var sprite)
            || !TryComp(coords.EntityId, out TransformComponent? relativeXform))
            return;

        if (!sprite.AllLayers.TryFirstOrDefault(x => (x.ActualRsi ?? x.Rsi) != null && x.RsiState != null, out var layer))
            return;

        if (layer.PixelSize.X != 32 || layer.PixelSize.Y != 32)
            return;

        var ent = Spawn(ImpactProto, coords);
        RecordPredictedEffect(ent); // Starlight
        var spriteComp = Comp<SpriteComponent>(ent);

        var xform = Transform(ent);
        var targetWorldRot = angle + _xform.GetWorldRotation(relativeXform);
        var delta = targetWorldRot - _xform.GetWorldRotation(xform);
        _xform.SetLocalRotationNoLerp(ent, xform.LocalRotation + delta, xform);

        _sprite.LayerSetRsi((ent, spriteComp), "unshaded", (layer!.ActualRsi ?? layer.Rsi)!);
        _sprite.LayerSetRsiState((ent, spriteComp), "unshaded", layer.RsiState);
        spriteComp["unshaded"].Visible = true;
        _displacement.TryAddDisplacement(_displacementEffect.Displacement, (ent, spriteComp), 0, "unshaded", out _);

        if (_holesEnabled && !HasComp<MobStateComponent>(target))
        {
            var radians = MathF.PI / 180f * (float)angle.Degrees;
            var holeCoords = coords.Offset(new Vector2(MathF.Cos(radians), MathF.Sin(radians)) * _random.NextFloat(0f, 0.5f));
            RecordPredictedEffect(Spawn(BulletHoleProto, holeCoords)); // Starlight-edit
        }

        if (_sparksEnabled
            && TryComp<PierceableComponent>(target, out var pierceable)
            && pierceable.Level >= PierceLevel.Metal)
            RecordPredictedEffect(Spawn(SparksProto, coords)); // Starlight-edit
    }
    private void RenderBullet(NetCoordinates coordinates, Angle angle, ExtendedSpriteSpecifier sprite, float distance, float length, float delay)
    {
        if (sprite.Sprite is not SpriteSpecifier.Rsi rsi)
            return;

        var coords = GetCoordinates(coordinates);

        if (!TryComp(coords.EntityId, out TransformComponent? relativeXform))
            return;

        var ent = Spawn(HitscanProto, coords);
        RecordPredictedEffect(ent); // Starlight
        var spriteComp = Comp<SpriteComponent>(ent);
        var spriteEnt = (ent, spriteComp);

        var xform = Transform(ent);
        var targetWorldRot = angle + _xform.GetWorldRotation(relativeXform);
        var delta = targetWorldRot - _xform.GetWorldRotation(xform);
        _xform.SetLocalRotationNoLerp(ent, xform.LocalRotation + delta, xform);

        spriteComp[EffectLayers.Unshaded].AutoAnimated = false;
        spriteComp[EffectLayers.Unshaded].Visible = true;
        _sprite.LayerSetSprite(spriteEnt, EffectLayers.Unshaded, rsi);
        _sprite.LayerSetRsiState(spriteEnt, EffectLayers.Unshaded, rsi.RsiState);
        _sprite.SetOffset(spriteEnt, new Vector2(1f, 0f));
        _sprite.SetRotation(spriteEnt, 1.5708f);
        _sprite.SetColor(spriteEnt, sprite.SpriteColor);
        _sprite.SetVisible(spriteEnt, delay == 0);

        var time = delay + length;

        var despawn = Comp<TimedDespawnComponent>(ent);
        despawn.Lifetime = (time / 1000) + 1000;

        if (delay != 0)
            Timer.Spawn((int)delay, () =>
            {
                if (TryComp(ent, out spriteComp))
                    _sprite.SetVisible((ent, spriteComp), true);
            });

        Timer.Spawn((int)time, () =>
        {
            if (TryComp(ent, out spriteComp))
                _sprite.SetVisible((ent, spriteComp), false);
        });

        var anim = new Animation()
        {
            Length = TimeSpan.FromMilliseconds(time),
            AnimationTracks =
                {
                    new AnimationTrackComponentProperty()
                    {
                        ComponentType = typeof(SpriteComponent),
                        Property = nameof(SpriteComponent.Offset),
                        KeyFrames =
                        {
                            new AnimationTrackProperty.KeyFrame(new Vector2(1f, 0f), delay / 1000),
                            new AnimationTrackProperty.KeyFrame(new Vector2(distance + 1.0f, 0f), time / 1000),
                            new AnimationTrackProperty.KeyFrame(new Vector2(distance + 1.0f, 0f), (time + 1000) / 1000),
                        },
                        InterpolationMode = AnimationInterpolationMode.Linear
                    }
                }
        };

        _animPlayer.Play(ent, anim, "hitscan-effect");
    }
    private void RenderFlash(NetCoordinates coordinates, Angle angle, SpriteSpecifier sprite, float distance, bool travel, bool end, float length, float delay)
    {
        if (end) length = 0;
        var time = delay + length + 100;

        if (sprite is not SpriteSpecifier.Rsi rsi)
            return;

        var coords = GetCoordinates(coordinates);

        if (!TryComp(coords.EntityId, out TransformComponent? relativeXform))
            return;

        var ent = Spawn(HitscanProto, coords);
        RecordPredictedEffect(ent); // Starlight
        var spriteEnt = (ent, Comp<SpriteComponent>(ent));

        var xform = Transform(ent);
        var targetWorldRot = angle + _xform.GetWorldRotation(relativeXform);
        var delta = targetWorldRot - _xform.GetWorldRotation(xform);
        _xform.SetLocalRotationNoLerp(ent, xform.LocalRotation + delta, xform);

        // Starlight-start
        if (_sprite.TryGetLayer(spriteEnt, EffectLayers.Unshaded, out var unshaded, false))
            _sprite.LayerSetAutoAnimated(unshaded, false);
        // Starlight-end

        _sprite.LayerSetSprite(spriteEnt, EffectLayers.Unshaded, rsi);
        _sprite.LayerSetRsiState(spriteEnt, EffectLayers.Unshaded, rsi.RsiState);
        if (travel)
        {
            _sprite.SetScale(spriteEnt, new Vector2(0.05f, 0.5f));
            _sprite.SetOffset(spriteEnt, new Vector2(distance * -0.5f, 0f));
        }
        else
            _sprite.SetScale(spriteEnt, new Vector2(1f, 0.5f));

        _sprite.LayerSetVisible(spriteEnt, EffectLayers.Unshaded, true); // Starlight-edit
        _sprite.SetColor(spriteEnt, Color.White.WithAlpha(_sensitivity.FlashAlpha)); // Starlight-edit

        var despawn = Comp<TimedDespawnComponent>(ent);
        despawn.Lifetime = (time / 1000) + 1000;

        if (delay != 0)
            Timer.Spawn((int)delay, () =>
            {
                if (!Deleted(ent))
                    _sprite.SetVisible(spriteEnt, true);
            }); // Starlight-edit

        Timer.Spawn((int)time, () =>
        {
            if (!Deleted(ent))
                _sprite.SetVisible(spriteEnt, false);
        });

        var anim = new Animation()
        {
            Length = TimeSpan.FromMilliseconds(time),
            AnimationTracks =
                {
                    new AnimationTrackSpriteFlick()
                    {
                        LayerKey = EffectLayers.Unshaded,
                        KeyFrames =
                        {
                            new AnimationTrackSpriteFlick.KeyFrame(rsi.RsiState, (time - 100) / 1000),
                        }
                    }
                }
        };

        if (travel)
        {
            anim.AnimationTracks.Add(new AnimationTrackComponentProperty()
            {
                ComponentType = typeof(SpriteComponent),
                Property = nameof(SpriteComponent.Scale),
                KeyFrames =
                        {
                            new AnimationTrackProperty.KeyFrame(new Vector2(0.05f, 0.5f), delay / 1000),
                            new AnimationTrackProperty.KeyFrame(new Vector2(distance, 0.5f), (time - 100) / 1000),
                            new AnimationTrackProperty.KeyFrame(new Vector2(distance, 0.5f), time / 1000),
                        },
                InterpolationMode = AnimationInterpolationMode.Cubic
            });
            anim.AnimationTracks.Add(new AnimationTrackComponentProperty()
            {
                ComponentType = typeof(SpriteComponent),
                Property = nameof(SpriteComponent.Offset),
                KeyFrames =
                        {
                            new AnimationTrackProperty.KeyFrame(new Vector2(distance * -0.5f, 0f), delay / 1000),
                            new AnimationTrackProperty.KeyFrame(new Vector2(0, 0f), (time - 100) / 1000),
                            new AnimationTrackProperty.KeyFrame(new Vector2(0, 0f), time / 1000),
                        },
                InterpolationMode = AnimationInterpolationMode.Cubic
            });
        }

        _animPlayer.Play(ent, anim, "hitscan-effect");
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Starlight - start
        if (_player.LocalEntity is not EntityUid entity) return;
        // I checked this change. Calling this directly cost 1 additional enum and makes it more accurate
        ContinuePredictedBursts(entity);
        if (_remoteControl.ControlledEntity is { } remoteEntity && remoteEntity != entity)
            ContinuePredictedBursts(remoteEntity);

        if (!Timing.IsFirstTimePredicted)
            return;

        if (!TryComp<CombatModeComponent>(entity, out var combat) || !combat.IsInCombatMode)
        {
            return;
        }
        // Starlight - end

        if (!TryGetGun(entity, out var gun))
        {
            return;
        }

        var useKey = gun.Comp.UseKey ? EngineKeyFunctions.Use : EngineKeyFunctions.UseSecondary;

        if (_inputSystem.CmdStates.GetState(useKey) != BoundKeyState.Down) // Starlight-edit
        {
            if (gun.Comp.ShotCounter != 0)
                RaisePredictiveEvent(new RequestStopShootEvent { Gun = GetNetEntity(gun) });
            return;
        }

        if (gun.Comp.NextFire > Timing.CurTime)
            return;

        var mousePos = _eyeManager.PixelToMap(_inputManager.MouseScreenPosition);

        if (mousePos.MapId == MapId.Nullspace)
        {
            if (gun.Comp.ShotCounter != 0)
                RaisePredictiveEvent(new RequestStopShootEvent { Gun = GetNetEntity(gun) });

            return;
        }

        // Starlight-edit: relative to the grid, not the shooter.
        var coordinates = TransformSystem.ToCoordinates(mousePos);

        // Starlight start
        // Everything's hitscan... so someone else'll have to port https://github.com/space-wizards/space-station-14/pull/39571
        NetEntity? target = null;
        if (_state.CurrentState is GameplayStateBase screen)
            target = GetNetEntity(screen.GetClickedEntity(mousePos));
        // Starlight end

        Log.Debug($"Sending shoot request tick {Timing.CurTick} / {Timing.CurTime}");

        RaisePredictiveEvent(new RequestShootEvent
        {
            Target = target,
            Coordinates = GetNetCoordinates(coordinates),
            Gun = GetNetEntity(gun),
            Continuous = _cfg.GetCVar(CCVars.ControlHoldToAttackRanged),
            Tick = Timing.CurTick, // Starlight
        });
    }

    public override void Shoot(Entity<GunComponent> gun, List<(EntityUid? Entity, IShootable Shootable)> ammo,
        EntityCoordinates fromCoordinates, EntityCoordinates toCoordinates, out bool userImpulse, out bool fired, EntityUid? user = null, bool throwItems = false) // Starlight-edit
    {
        userImpulse = true;
        fired = false; // Starlight

        // Rather than splitting client / server for every ammo provider it's easier
        // to just delete the spawned entities. This is for programmer sanity despite the wasted perf.
        // This also means any ammo specific stuff can be grabbed as necessary.
        var direction = TransformSystem.ToMapCoordinates(fromCoordinates).Position - TransformSystem.ToMapCoordinates(toCoordinates).Position;
        var worldAngle = direction.ToAngle().Opposite();

        // Starlight-start
        var fromMap = TransformSystem.ToMapCoordinates(fromCoordinates);
        var toMap = TransformSystem.ToMapCoordinates(toCoordinates).Position;
        var mapDirection = GetShotMapDirection(gun, fromMap.Position, toMap);
        var ammoIndex = -1;
        // Starlight-end

        foreach (var (ent, shootable) in ammo)
        {
            ammoIndex++; // Starlight
            if (throwItems)
            {
                PlayPredictedAudio(gun.Comp.SoundGunshotModified, gun, user); // Starlight - predicted gunshot audio for remote shooters
                Recoil(user, direction, gun.Comp.CameraRecoilScalarModified);
                fired = true; // Starlight
                if (IsClientSide(ent!.Value))
                    Del(ent.Value);
                else
                    RemoveShootable(ent.Value);
                continue;
            }

            // TODO: Clean this up in a gun refactor at some point - too much copy pasting
            switch (shootable)
            {
                case CartridgeAmmoComponent cartridge:
                    if (!cartridge.Spent)
                    {
                        SetCartridgeSpent(ent!.Value, cartridge, true);
                        MuzzleFlash(gun, cartridge, worldAngle, user);
                        PlayPredictedAudio(gun.Comp.SoundGunshotModified, gun, user); // Starlight
                        Recoil(user, direction, gun.Comp.CameraRecoilScalarModified);
                        fired = true; // Starlight
                        PredictCartridge(gun, cartridge.Prototype, ammoIndex, fromMap, mapDirection, user); // Starlight
                        // TODO: Can't predict entity deletions.
                        //if (cartridge.DeleteOnSpawn)
                        //    Del(cartridge.Owner);
                    }
                    else
                    {
                        userImpulse = false;
                        PlayPredictedAudio(gun.Comp.SoundEmpty, gun, user); // Starlight
                    }

                    // Starlight-start
                    if (!cartridge.DeleteOnSpawn && !Containers.IsEntityInContainer(ent!.Value) && !gun.Comp.Pump)
                        PlayPredictedAudio(cartridge.EjectSound, gun, user, EjectSoundParams); // Starlight
                    // Starlight-end

                    if (IsClientSide(ent!.Value))
                        Del(ent.Value);

                    break;
                case AmmoComponent newAmmo:
                    MuzzleFlash(gun, newAmmo, worldAngle, user);
                    PlayPredictedAudio(gun.Comp.SoundGunshotModified, gun, user); // Starlight
                    Recoil(user, direction, gun.Comp.CameraRecoilScalarModified);
                    fired = true; // Starlight
                    if (IsClientSide(ent!.Value))
                        Del(ent.Value);
                    else
                        RemoveShootable(ent.Value);
                    break;
                case HitscanAmmoComponent:
                    PlayPredictedAudio(gun.Comp.SoundGunshotModified, gun, user); // Starlight
                    Recoil(user, direction, gun.Comp.CameraRecoilScalarModified);
                    fired = true; // Starlight
                    // Starlight-start
                    if (ent != null)
                        PredictHitscan(gun, ent.Value, GetHitscanSeed(gun, ammoIndex, 0), fromMap, mapDirection.Normalized(), (toMap - fromMap.Position).Length(), user);
                    // Starlight-end
                    break;
            }
        }
    }

    private void Recoil(EntityUid? user, Vector2 recoil, float recoilScalar)
    {
        if (!Timing.IsFirstTimePredicted || user == null || recoil == Vector2.Zero || recoilScalar == 0)
            return;

        //Starlight begin | ES Screenshake
        var shakeIntensity = _cfg.GetCVar(CCVars.ScreenShakeIntensity);
        _recoil.KickCamera(user.Value, recoil.Normalized() * (0.5f + ((0.13f - 0.5f) * shakeIntensity)) * recoilScalar);
        //Starlight end
    }

    protected override void Popup(string message, EntityUid? uid, EntityUid? user)
    {
        if (uid == null || user == null || !Timing.IsFirstTimePredicted)
            return;

        PopupSystem.PopupEntity(message, uid.Value, user.Value);
    }

    protected override void CreateEffect(EntityUid gunUid, MuzzleFlashEvent message, EntityUid? tracked = null)
    {
        if (!Timing.IsFirstTimePredicted)
            return;

        // EntityUid check added to stop throwing exceptions due to https://github.com/space-wizards/space-station-14/issues/28252
        // TODO: Check to see why invalid entities are firing effects.
        if (gunUid == EntityUid.Invalid)
        {
            Log.Debug($"Invalid Entity sent MuzzleFlashEvent (proto: {message.Prototype}, gun: {ToPrettyString(gunUid)})");
            return;
        }

        var gunXform = Transform(gunUid);
        var gridUid = gunXform.GridUid;
        EntityCoordinates coordinates;

        if (TryComp(gridUid, out MapGridComponent? mapGrid))
        {
            coordinates = new EntityCoordinates(gridUid.Value, _maps.LocalToGrid(gridUid.Value, mapGrid, gunXform.Coordinates));
        }
        else if (gunXform.MapUid != null)
        {
            coordinates = new EntityCoordinates(gunXform.MapUid.Value, TransformSystem.GetWorldPosition(gunXform));
        }
        else
        {
            return;
        }

        var ent = Spawn(message.Prototype, coordinates);
        TransformSystem.SetWorldRotationNoLerp(ent, message.Angle);

        if (tracked != null)
        {
            var track = EnsureComp<TrackUserComponent>(ent);
            track.User = tracked;
            track.Offset = Vector2.UnitX / 2f;
        }

        var lifetime = 0.4f;

        if (TryComp<TimedDespawnComponent>(gunUid, out var despawn))
        {
            lifetime = despawn.Lifetime;
        }

        var anim = new Animation()
        {
            Length = TimeSpan.FromSeconds(lifetime),
            AnimationTracks =
            {
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(SpriteComponent),
                    Property = nameof(SpriteComponent.Color),
                    InterpolationMode = AnimationInterpolationMode.Linear,
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(Color.White.WithAlpha(_sensitivity.FlashAlpha), 0), // Starlight-edit
                        new AnimationTrackProperty.KeyFrame(Color.White.WithAlpha(0f), lifetime)
                    }
                }
            }
        };

        _animPlayer.Play(ent, anim, "muzzle-flash");
        // Starlight-start
        if (_sensitivity.ReducedFlashing)
            return;
        // Starlight-end

        if (!TryComp(gunUid, out PointLightComponent? light))
        {
            light = Factory.GetComponent<PointLightComponent>();
            light.NetSyncEnabled = false;
            AddComp(gunUid, light);
        }

        Lights.SetEnabled(gunUid, true, light);
        Lights.SetRadius(gunUid, 2f, light);
        Lights.SetColor(gunUid, Color.FromHex("#cc8e2b"), light);
        Lights.SetEnergy(gunUid, 5f, light);

        var animTwo = new Animation()
        {
            Length = TimeSpan.FromSeconds(lifetime),
            AnimationTracks =
            {
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(PointLightComponent),
                    Property = nameof(PointLightComponent.Energy),
                    InterpolationMode = AnimationInterpolationMode.Linear,
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(5f, 0),
                        new AnimationTrackProperty.KeyFrame(0f, lifetime)
                    }
                },
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(PointLightComponent),
                    Property = nameof(PointLightComponent.AnimatedEnable),
                    InterpolationMode = AnimationInterpolationMode.Linear,
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(true, 0),
                        new AnimationTrackProperty.KeyFrame(false, lifetime)
                    }
                }
            }
        };

        var uidPlayer = EnsureComp<AnimationPlayerComponent>(gunUid);

        _animPlayer.Stop(gunUid, uidPlayer, "muzzle-flash-light");
        _animPlayer.Play((gunUid, uidPlayer), animTwo, "muzzle-flash-light");
    }

    // Starlight: it is shared now; hitscan impact sounds are predicted in GunSystem.Prediction.cs.
    public override void PlayImpactSound(EntityUid otherEntity, DamageSpecifier? modifiedDamage, SoundSpecifier? weaponSound, bool forceWeaponSound) { }
}
