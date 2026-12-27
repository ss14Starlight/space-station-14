using Content.Server.Chat.Systems;
using Content.Server.Construction;
using Content.Server.Destructible;
using Content.Server.Ghost;
using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Mind;
using Content.Server.Power.Components;
using Content.Server.Roles;
using Content.Server.Spawners.Components;
using Content.Server.Spawners.EntitySystems;
using Content.Server.Station.Systems;
using Content.Shared.Alert;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Destructible;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.DoAfter;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Power.Components;
using Content.Shared.Rejuvenate;
using Content.Shared.Roles;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Speech.Components;
using Content.Shared.StationAi;
using Content.Shared.Turrets;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Server.Containers;
using Robust.Shared.Containers;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using static Content.Server.Chat.Systems.ChatSystem;
using Content.Server.Medical.SuitSensors;
using Content.Shared.Follower.Components;
using Content.Shared.Follower;
using Content.Shared.Humanoid;
using Content.Shared.Medical.SuitSensor;
using Content.Shared.Medical.SuitSensors;
using Content.Shared.Mobs.Components;
using Content.Shared.Warps;
using Robust.Shared.Map;
using Content.Shared._Starlight.Silicons.Borgs;
using Content.Shared._Starlight.StationAi;
using Content.Shared.Tag;

namespace Content.Server.Silicons.StationAi;

public sealed partial class StationAiSystem : SharedStationAiSystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedTransformSystem _xforms = default!;
    [Dependency] private ContainerSystem _container = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private RoleSystem _roles = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private GhostSystem _ghost = default!;
    [Dependency] private ToggleableGhostRoleSystem _ghostrole = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private DestructibleSystem _destructible = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedPopupSystem _popups = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private StationJobsSystem _stationJobs = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    // Starlight Start
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private TagSystem _tags = default!;
    [Dependency] private SuitSensorSystem _suitSensors = default!;
    [Dependency] private FollowerSystem _followerSystem = default!;
    [Dependency] private StationAiVisionSystem _aiVision = default!;
    // Starlight End

    private readonly HashSet<Entity<StationAiCoreComponent>> _stationAiCores = new();

    // Starlight-start
    private readonly ProtoId<TagPrototype> _ignoreWarpTag = new("GhostOnlyWarp");
    private readonly Dictionary<EntityUid, EntityUid> _activeFollowTargets = new();
    private readonly List<EntityUid> _followTargetsToRemove = new();
    private readonly ISawmill _warpSawmill = Logger.GetSawmill("stationai.warp");
    private float _followCheckAccumulator;
    private const float FollowCheckInterval = 1f;
    // Starlight-end

    private readonly ProtoId<ChatNotificationPrototype> _turretIsAttackingChatNotificationPrototype = "TurretIsAttacking";
    private readonly ProtoId<ChatNotificationPrototype> _aiWireSnippedChatNotificationPrototype = "AiWireSnipped";
    private readonly ProtoId<ChatNotificationPrototype> _aiLosingPowerChatNotificationPrototype = "AiLosingPower";
    private readonly ProtoId<ChatNotificationPrototype> _aiCriticalPowerChatNotificationPrototype = "AiCriticalPower";
    private readonly ProtoId<ChatNotificationPrototype> _aiTakingDamageChatNotificationPrototype = "AiTakingDamage";

    private readonly ProtoId<JobPrototype> _stationAiJob = "StationAi";
    private readonly EntProtoId _stationAiBrain = "StationAiBrainConstructed"; // SL edit

    private readonly ProtoId<AlertPrototype> _batteryAlert = "AiBattery";
    private readonly ProtoId<AlertPrototype> _damageAlert = "BorgHealth";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StationAiCoreComponent, AfterConstructionChangeEntityEvent>(AfterConstructionChangeEntity);
        SubscribeLocalEvent<StationAiCoreComponent, ContainerSpawnEvent>(OnContainerSpawn);
        SubscribeLocalEvent<StationAiCoreComponent, ApcPowerReceiverBatteryChangedEvent>(OnApcBatteryChanged);
        SubscribeLocalEvent<StationAiCoreComponent, ChargeChangedEvent>(OnChargeChanged);
        SubscribeLocalEvent<StationAiCoreComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<StationAiCoreComponent, DestructionEventArgs>(OnDestruction);
        SubscribeLocalEvent<StationAiCoreComponent, DoAfterAttemptEvent<IntellicardDoAfterEvent>>(OnDoAfterAttempt);
        SubscribeLocalEvent<StationAiCoreComponent, RejuvenateEvent>(OnRejuvenate);
        SubscribeLocalEvent<ExpandICChatRecipientsEvent>(OnExpandICChatRecipients);
        SubscribeLocalEvent<StationAiTurretComponent, AmmoShotEvent>(OnAmmoShot);
        SubscribeLocalEvent<SuitSensorComponent, SuitSensorModeChangedEvent>(OnSuitSensorModeChanged); // Starlight
        SubscribeLocalEvent<FollowerComponent, StoppedFollowingEntityEvent>(OnFollowerStoppedFollowing); // Starlight
        SubscribeNetworkEvent<StationAiWarpRequestEvent>(OnStationAiWarpRequest); // Starlight
        SubscribeNetworkEvent<StationAiWarpToTargetEvent>(OnStationAiWarpToTarget); // Starlight
    }

    #region Starlight
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _followCheckAccumulator += frameTime;
        if (_followCheckAccumulator < FollowCheckInterval)
            return;

        _followCheckAccumulator -= FollowCheckInterval;

        // Early exit if no one is being followed
        if (_activeFollowTargets.Count == 0)
            return;

        // Check if any followed targets are outside camera view
        _followTargetsToRemove.Clear();

        foreach (var (target, follower) in _activeFollowTargets)
        {
            if (!Exists(target) || !Exists(follower))
            {
                _followTargetsToRemove.Add(target);
                continue;
            }

            // Check if target is outside AI camera view
            if (_aiVision.IsOutsideCameraViewCached(target))
            {
                _followerSystem.StopFollowingEntity(follower, target);
                _followTargetsToRemove.Add(target);
            }
        }

        foreach (var target in _followTargetsToRemove)
        {
            _activeFollowTargets.Remove(target);
        }
    }

    private void OnStationAiWarpRequest(StationAiWarpRequestEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { Valid: true } actor || !HasComp<StationAiHeldComponent>(actor))
        {
            _warpSawmill.Debug($"Ignoring warp target request from session {args.SenderSession.UserId} without a valid Station AI entity.");
            return;
        }

        if (!TryGetCore(actor, out var coreEntity) || coreEntity.Comp == null)
        {
            _warpSawmill.Warning($"Station AI {Name(actor)} ({actor}) requested warp targets but is not inserted into a core.");
            return;
        }

        var targets = new List<StationAiWarpTarget>();

        CollectCrewWarpTargets(actor, targets); // Starlight
        CollectLocationWarpTargets(actor, coreEntity.Comp.RemoteEntity, targets); // Starlight

        if (targets.Count == 0)
            _warpSawmill.Debug($"No warp targets available for Station AI {Name(actor)} ({actor}).");

        RaiseNetworkEvent(new StationAiWarpTargetsEvent(targets), args.SenderSession.Channel);
    }

    private void OnStationAiWarpToTarget(StationAiWarpToTargetEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { Valid: true } actor || !HasComp<StationAiHeldComponent>(actor))
        {
            _warpSawmill.Debug($"Ignoring warp request from session {args.SenderSession.UserId} without a valid Station AI entity.");
            return;
        }

        var target = GetEntity(msg.Target);
        if (!Exists(target))
        {
            _warpSawmill.Warning($"Station AI {Name(actor)} ({actor}) attempted to warp to missing entity {msg.Target}.");
            return;
        }

        if (!CanAccessGrid((actor, null), Transform(target).GridUid)) // Starlight
        {
            _warpSawmill.Debug($"Station AI {Name(actor)} ({actor}) attempted to warp to inaccessible target {Name(target)} ({target}).");
            return;
        }

        if (!TryWarpEyeToEntity((actor, null), target)) // Starlight
            _warpSawmill.Debug($"Station AI {Name(actor)} ({actor}) warp to {Name(target)} ({target}) rejected by TryWarpEyeToEntity.");
    }

    /// <summary>
    /// Populates the warp target buffer with crew members whose suit sensors are broadcasting coordinates.
    /// </summary>
    private void CollectCrewWarpTargets(EntityUid actor, List<StationAiWarpTarget> buffer)
    {
        var processed = new HashSet<EntityUid>();
        var enumerator = EntityQueryEnumerator<SuitSensorComponent, TransformComponent>();

        while (enumerator.MoveNext(out var sensorUid, out var sensor, out var xform))
        {
            if (sensor.Mode != SuitSensorMode.SensorCords)
                continue;

            var status = _suitSensors.GetSensorState((sensorUid, sensor, xform));
            if (status?.Coordinates == null)
                continue;

            var ownerUid = GetEntity(status.OwnerUid);
            if (!Exists(ownerUid))
                continue;

            if (!processed.Add(ownerUid))
                continue;

            if (!HasComp<HumanoidAppearanceComponent>(ownerUid))
                continue;

            // Starlight - start
            if (!CanAccessGrid((actor, null), Transform(ownerUid).GridUid))
                continue;
            // Starlight - end

            // Don't show crew members outside of camera view
            if (_aiVision.IsOutsideCameraViewCached(ownerUid)) // starlight
                continue;

            var display = string.IsNullOrWhiteSpace(status.Job)
                ? status.Name
                : $"{status.Name} ({status.Job})";

            buffer.Add(new StationAiWarpTarget(GetNetEntity(ownerUid), display, StationAiWarpTargetType.Crew));
        }
    }

    private void CollectLocationWarpTargets(EntityUid actor, EntityUid? remoteEntity, List<StationAiWarpTarget> buffer)
    {
        var query = AllEntityQuery<WarpPointComponent, TransformComponent>();

        while (query.MoveNext(out var uid, out var warp, out var _))
        {
            if (remoteEntity == uid)
            {
                _warpSawmill.Debug($"Skipping remote entity {uid} while building warp locations for Station AI {Name(actor)} ({actor}).");
                continue;
            }

            if (string.IsNullOrWhiteSpace(warp.Location))
                continue;

            // Starlight Start
            if (_tags.HasTag(uid, _ignoreWarpTag))
                continue;
            // Starlight End

            // Starlight - start
            if (!CanAccessGrid((actor, null), Transform(uid).GridUid))
            {
                _warpSawmill.Debug($"Skipping warp point {Name(uid)} ({uid}) outside AI grid access list.");
                continue;
            }
            // Starlight - end

            var name = warp.Location ?? Name(uid);
            buffer.Add(new StationAiWarpTarget(GetNetEntity(uid), name, StationAiWarpTargetType.Location));
        }
    }

    /// <summary>Attempts to warp the Station AI eye to coordinates on a grid the AI is allowed to access.</summary>
    public bool TryWarpEyeToCoordinates(Entity<StationAiHeldComponent?> user, EntityCoordinates coordinates, bool popupOnFailure = true) // Starlight
    {
        Resolve(user, ref user.Comp, false);

        bool Fail()
        {
            if (popupOnFailure)
                _popups.PopupClient(Loc.GetString("ai-device-not-responding"), user.Owner, PopupType.MediumCaution); // Starlight

            return false;
        }

        if (user.Comp == null)
            return Fail();

        if (!TryGetCore(user.Owner, out var coreEntity) || coreEntity.Comp == null)
            return Fail();

        var coreUid = coreEntity.Owner;

        if (!TryComp<StationAiCoreComponent>(coreUid, out var core))
            return Fail();

        if (!core.Remote)
            SwitchRemoteEntityMode((coreUid, core), true);

        if (!TryComp<StationAiCoreComponent>(coreUid, out core) || core.RemoteEntity is not { Valid: true } remoteEye || !Exists(remoteEye)) // Starlight-edit
            return Fail();

        if (!_xforms.IsValid(coordinates))
            return Fail();

        var mapCoordinates = _xforms.ToMapCoordinates(coordinates, logError: false);

        if (mapCoordinates == MapCoordinates.Nullspace)
            return Fail();

        if (!_map.TryFindGridAt(mapCoordinates, out var gridUid, out _))
            return Fail();

        // Starlight - start
        if (!CanAccessGrid((user, null), gridUid))
            return Fail();
        // Starlight - end

        var targetCoords = _xforms.ToCoordinates((gridUid, Transform(gridUid)), mapCoordinates);

        if (!_xforms.IsValid(targetCoords))
            return Fail();

        _xforms.SetCoordinates(remoteEye, targetCoords);
        _xforms.AttachToGridOrMap(remoteEye, Transform(remoteEye));
        return true;
    }

    ///<summary>Attempts to warp the Station AI eye to an entity on a grid the AI is allowed to access.</summary>
    public bool TryWarpEyeToEntity(Entity<StationAiHeldComponent?> user, EntityUid target, bool popupOnFailure = true)
    {
        Resolve(user, ref user.Comp, false);

        bool Fail()
        {
            if (popupOnFailure)
                _popups.PopupClient(Loc.GetString("ai-device-not-responding"), user.Owner, PopupType.MediumCaution);

            return false;
        }

        if (!TryGetCore(user.Owner, out var coreEntity) || coreEntity.Comp == null)
            return Fail();

        if (!TryComp<StationAiCoreComponent>(coreEntity.Owner, out var core))
            return Fail();

        if (!core.Remote)
            SwitchRemoteEntityMode((coreEntity.Owner, core), true);

        if (!TryComp<StationAiCoreComponent>(coreEntity.Owner, out core) || core.RemoteEntity is not { Valid: true } remoteEye || !Exists(remoteEye)) // Starlight-edit
            return Fail();

        var remoteXform = Transform(remoteEye);

        if (HasComp<StationAiHeldComponent>(user) && !CanAccessGrid((user, null), Transform(target).GridUid))
        {
            StopFollowingTarget(remoteEye, target);
            return Fail();
        }

        if ((TryComp(target, out WarpPointComponent? warp) && warp.Follow) || HasComp<MobStateComponent>(target))
        {
            var orbit = user.Comp == null;
            _followerSystem.StartFollowingEntity(remoteEye, target, orbit);
            if (!orbit)
                _activeFollowTargets[target] = remoteEye;
            else
                _activeFollowTargets.Remove(target);
            return true;
        }

        if (HasComp<FollowerComponent>(remoteEye))
        {
            var parent = remoteXform.ParentUid;
            if (parent.IsValid())
            {
                _followerSystem.StopFollowingEntity(remoteEye, parent);
                if (_activeFollowTargets.TryGetValue(parent, out var follower) && follower == remoteEye)
                    _activeFollowTargets.Remove(parent);
            }
        }

        return TryWarpEyeToCoordinates(user, Transform(target).Coordinates, popupOnFailure);
    }

    private void StopFollowingTarget(EntityUid remoteEye, EntityUid target)
    {
        if (_activeFollowTargets.TryGetValue(target, out var follower) && follower == remoteEye)
            _activeFollowTargets.Remove(target);

        if (!HasComp<FollowerComponent>(remoteEye))
            return;

        var parent = Transform(remoteEye).ParentUid;
        if (parent == target)
            _followerSystem.StopFollowingEntity(remoteEye, target);
    }

    private void OnSuitSensorModeChanged(Entity<SuitSensorComponent> ent, ref SuitSensorModeChangedEvent args)
    {
        if (args.Mode == SuitSensorMode.SensorCords)
            return;

        if (ent.Comp.User is not { } wearer || !_activeFollowTargets.TryGetValue(wearer, out var follower))
            return;

        if (TryComp(follower, out FollowerComponent? followerComp) && followerComp.Following == wearer)
            _followerSystem.StopFollowingEntity(follower, wearer);

        _activeFollowTargets.Remove(wearer);
    }

    private void OnFollowerStoppedFollowing(Entity<FollowerComponent> ent, ref StoppedFollowingEntityEvent args)
    {
        if (_activeFollowTargets.TryGetValue(args.Following, out var follower) && follower == args.Follower)
            _activeFollowTargets.Remove(args.Following);
    }
    #endregion
    // Starlight-end

    private void AfterConstructionChangeEntity(Entity<StationAiCoreComponent> ent, ref AfterConstructionChangeEntityEvent args)
    {
        if (!_container.TryGetContainer(ent, StationAiCoreComponent.BrainContainer, out var container) ||
            container.Count == 0)
        {
            return;
        }

        var brain = container.ContainedEntities[0];
        var hasMind = _mind.TryGetMind(brain, out var mindId, out var mind);

        if (hasMind || HasComp<GhostRoleComponent>(brain))
        {
            var aiBrain = Spawn(_stationAiBrain, Transform(ent.Owner).Coordinates);

            if (hasMind)
            {
                // Found an existing mind to transfer into the AI core
                _roles.MindAddJobRole(mindId, mind, false, _stationAiJob);
                _mind.TransferTo(mindId, aiBrain);
            }
            else
            {
                // If the brain had a ghost role attached, activate the station AI ghost role
                _ghostrole.ActivateGhostRole(aiBrain);

                // Set the new AI brain to the 'rebooting' state
                if (TryComp<StationAiCustomizationComponent>(aiBrain, out var customization))
                    SetStationAiState((aiBrain, customization), StationAiState.Rebooting);

            }

            // Delete the new AI brain if it cannot be inserted into the core
            if (!TryComp<StationAiHolderComponent>(ent, out var targetHolder) ||
                !_slots.TryInsert(ent, targetHolder.Slot, aiBrain, null))
            {
                QueueDel(aiBrain);
            }
        }

        // TODO: We should consider keeping the borg brain inside the AI core.
        // When the core is destroyed, the station AI can be transferred into the brain,
        // then dropped on the ground. The deceased AI can then be revived later,
        // instead of being lost forever.
        QueueDel(brain);
    }

    private void OnContainerSpawn(Entity<StationAiCoreComponent> ent, ref ContainerSpawnEvent args)
    {
        // Ensure that players that recently joined the round will spawn
        // into an AI core that has a full battery and full integrity.
        if (TryComp<BatteryComponent>(ent, out var battery))
        {
            _battery.SetCharge((ent, battery), battery.MaxCharge);
        }

        _damageable.ClearAllDamage(ent.Owner);
    }

    protected override void OnAiInsert(Entity<StationAiCoreComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        base.OnAiInsert(ent, ref args);

        // Starlight - start
        if (args.Container.ID == StationAiCoreComponent.Container)
        {
            if (TryComp<StationAIShuntableComponent>(args.Entity, out var shuntable))
                shuntable.SlotReservationStation = _station.GetOwningStation(ent.Owner);

            _containerSpawnJobSlots.RefreshJobSlots();
        }
        // Starlight - end

        UpdateBatteryAlert(ent);
        UpdateCoreIntegrityAlert(ent);
        UpdateDamagedAccent(ent);
    }

    protected override void OnAiRemove(Entity<StationAiCoreComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        base.OnAiRemove(ent, ref args);

        // Starlight - start
        if (args.Container.ID == StationAiCoreComponent.Container)
        {
            if (TryComp<StationAIShuntableComponent>(args.Entity, out var shuntable)) // Starlight
                shuntable.SlotReservationStation = _station.GetOwningStation(ent.Owner); // Starlight

            _containerSpawnJobSlots.RefreshJobSlots(allowAiSlotIncrease: false);
            AnnounceAiCoreConnectionLost(args.Entity, ent.Owner);
        }
        // Starlight - end

        _alerts.ClearAlert(args.Entity, _batteryAlert);
        _alerts.ClearAlert(args.Entity, _damageAlert);

        if (TryComp<DamagedSiliconAccentComponent>(args.Entity, out var accent))
        {
            accent.OverrideChargeLevel = null;
            accent.OverrideTotalDamage = null;
            accent.DamageAtMaxCorruption = null;
        }
    }

    protected override void OnMobStateChanged(Entity<StationAiCustomizationComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Alive)
        {
            // Starlight - start
            if (args.OldMobState == MobState.Alive)
                AnnounceAiOffline(ent.Owner);
            // Starlight - end

            SetStationAiState(ent, StationAiState.Dead);
            return;
        }

        var state = StationAiState.Rebooting;

        if (_mind.TryGetMind(ent, out var _, out var mind) && !mind.IsVisitingEntity)
        {
            state = StationAiState.Occupied;
        }

        if (TryGetCore(ent, out var aiCore) && aiCore.Comp != null)
        {
            var aiCoreEnt = (aiCore.Owner, aiCore.Comp);

            if (SetupEye(aiCoreEnt))
                AttachEye(aiCoreEnt);
        }

        SetStationAiState(ent, state);
    }

    private void OnDestruction(Entity<StationAiCoreComponent> ent, ref DestructionEventArgs args)
    {
        var station = _station.GetOwningStation(ent);

        if (station == null)
            return;

        if (!HasComp<ContainerSpawnPointComponent>(ent))
            return;

        // If the destroyed core could act as a player spawn point,
        // reduce the number of available AI jobs by one
        _stationJobs.TryAdjustJobSlot(station.Value, _stationAiJob, -1, false, true);
    }

    private void OnApcBatteryChanged(Entity<StationAiCoreComponent> ent, ref ApcPowerReceiverBatteryChangedEvent args)
    {
        // Starlight - start
        if (!args.Enabled)
        {
            _delayedEvent.Cancel(ent.Owner, AiPowerLossAlertEventId);
            return;
        }
        // Starlight - end

        if (!TryGetHeld((ent.Owner, ent.Comp), out var held))
            return;

        _delayedEvent.Schedule(ent.Owner, AiPowerLossAlertEventId, _aiPowerLossAlertDelay); // Starlight
    }

    private void OnChargeChanged(Entity<StationAiCoreComponent> entity, ref ChargeChangedEvent args)
    {
        UpdateBatteryAlert(entity);
        UpdateDamagedAccent(entity);
    }

    private void OnDamageChanged(Entity<StationAiCoreComponent> entity, ref DamageChangedEvent args)
    {
        UpdateCoreIntegrityAlert(entity, args.DamageIncreased);
        UpdateDamagedAccent(entity);
    }

    // TODO: This should just read the current damage and charge when speaking instead of updating the component all the time even if we don't even use it.
    private void UpdateDamagedAccent(Entity<StationAiCoreComponent> ent)
    {
        if (!TryGetHeld((ent.Owner, ent.Comp), out var held))
            return;

        if (!TryComp<DamagedSiliconAccentComponent>(held, out var accent))
            return;

        if (TryComp<BatteryComponent>(ent, out var battery))
            accent.OverrideChargeLevel = _battery.GetChargeLevel((ent.Owner, battery));

        if (TryComp<DamageableComponent>(ent, out var damageable))
            accent.OverrideTotalDamage = _damageable.GetTotalDamage((ent, damageable));

        if (TryComp<DestructibleComponent>(ent, out var destructible))
            accent.DamageAtMaxCorruption = _destructible.DestroyedAt(ent, destructible);

        Dirty(held.Value, accent);
    }

    private void UpdateBatteryAlert(Entity<StationAiCoreComponent> ent)
    {
        if (!TryComp<BatteryComponent>(ent, out var battery))
            return;

        if (!TryGetHeld((ent.Owner, ent.Comp), out var held))
            return;

        if (!_proto.TryIndex(_batteryAlert, out var proto))
            return;

        var chargePercent = _battery.GetChargeLevel((ent.Owner, battery));
        var chargeLevel = Math.Round(chargePercent * proto.MaxSeverity);

        _alerts.ShowAlert(held.Value, _batteryAlert, (short)Math.Clamp(chargeLevel, 0, proto.MaxSeverity));

        if (TryComp<ApcPowerReceiverBatteryComponent>(ent, out var apcBattery) &&
            apcBattery.Enabled &&
            chargePercent < 0.2)
        {
            var ev = new ChatNotificationEvent(_aiCriticalPowerChatNotificationPrototype, ent);
            RaiseLocalEvent(held.Value, ref ev);
        }
    }

    private void UpdateCoreIntegrityAlert(Entity<StationAiCoreComponent> ent, bool damageIncreased = false)
    {
        if (!TryComp<DamageableComponent>(ent, out var damageable))
            return;

        if (!TryComp<DestructibleComponent>(ent, out var destructible))
            return;

        if (!TryGetHeld((ent.Owner, ent.Comp), out var held))
            return;

        if (!_proto.TryIndex(_damageAlert, out var proto))
            return;

        var damagePercent = _damageable.GetTotalDamage((ent, damageable)) / _destructible.DestroyedAt(ent, destructible);
        var damageLevel = Math.Round(damagePercent.Float() * proto.MaxSeverity);

        _alerts.ShowAlert(held.Value, _damageAlert, (short)Math.Clamp(damageLevel, 0, proto.MaxSeverity));

        if (damageIncreased)
        {
            var ev = new ChatNotificationEvent(_aiTakingDamageChatNotificationPrototype, ent);
            RaiseLocalEvent(held.Value, ref ev);
        }
    }

    private void OnDoAfterAttempt(Entity<StationAiCoreComponent> ent, ref DoAfterAttemptEvent<IntellicardDoAfterEvent> args)
    {
        if (TryGetHeld((ent.Owner, ent.Comp), out _))
            return;

        // Prevent AIs from being uploaded into an unpowered or broken AI core.

        if (TryComp<ApcPowerReceiverComponent>(ent, out var apcPower) && !apcPower.Powered)
        {
            _popups.PopupEntity(Loc.GetString("station-ai-has-no-power-for-upload"), ent, args.Event.User);
            args.Cancel();
        }
        else if (TryComp<DestructibleComponent>(ent, out var destructible) && destructible.IsBroken)
        {
            _popups.PopupEntity(Loc.GetString("station-ai-is-too-damaged-for-upload"), ent, args.Event.User);
            args.Cancel();
        }
    }

    public override void KillHeldAi(Entity<StationAiCoreComponent> ent)
    {
        base.KillHeldAi(ent);

        if (TryGetHeld((ent.Owner, ent.Comp), out var held) &&
            _mind.TryGetMind(held.Value, out var mindId, out var mind))
        {
            _ghost.OnGhostAttempt(mindId, canReturnGlobal: true, mind: mind);
            RemComp<StationAiOverlayComponent>(held.Value);
        }

        ClearEye(ent);
    }

    private void OnRejuvenate(Entity<StationAiCoreComponent> ent, ref RejuvenateEvent args)
    {
        if (TryGetHeld((ent.Owner, ent.Comp), out var held))
        {
            _mobState.ChangeMobState(held.Value, MobState.Alive);
            EnsureComp<StationAiOverlayComponent>(held.Value);
        }

        if (TryComp<StationAiHolderComponent>(ent, out var holder))
        {
            _appearance.SetData(ent, StationAiVisuals.Broken, false);
            UpdateAppearance((ent, holder));
        }
    }

    private void OnExpandICChatRecipients(ExpandICChatRecipientsEvent ev)
    {
        var xformQuery = GetEntityQuery<TransformComponent>();
        var sourceXform = Transform(ev.Source);
        var sourcePos = _xforms.GetWorldPosition(sourceXform, xformQuery);

        // This function ensures that chat popups appear on camera views that have connected microphones.
        var query = EntityQueryEnumerator<StationAiCoreComponent, TransformComponent>();
        while (query.MoveNext(out var ent, out var entStationAiCore, out var entXform))
        {
            var stationAiCore = new Entity<StationAiCoreComponent?>(ent, entStationAiCore);

            if (!TryGetHeld(stationAiCore, out var insertedAi) || !TryComp(insertedAi, out ActorComponent? actor))
                continue;

            if (stationAiCore.Comp?.RemoteEntity == null || stationAiCore.Comp.Remote)
                continue;

            if (!TryComp(stationAiCore.Comp.RemoteEntity.Value, out TransformComponent? xform)) // Starlight-edit: the eye can be deleted before the core
                continue;

            var range = (xform.MapID != sourceXform.MapID)
                ? -1
                : (sourcePos - _xforms.GetWorldPosition(xform, xformQuery)).Length();

            if (range < 0 || range > ev.VoiceRange)
                continue;

            ev.Recipients.TryAdd(actor.PlayerSession, new ICChatRecipientData(range, false));
        }
    }

    private void OnAmmoShot(Entity<StationAiTurretComponent> ent, ref AmmoShotEvent args)
    {
        var xform = Transform(ent);

        if (!TryComp(xform.GridUid, out MapGridComponent? grid))
            return;

        var ais = GetStationAIs(xform.GridUid.Value);

        foreach (var ai in ais)
        {
            var ev = new ChatNotificationEvent(_turretIsAttackingChatNotificationPrototype, ent);

            if (TryComp<DeviceNetworkComponent>(ent, out var deviceNetwork))
                ev.SourceNameOverride = Loc.GetString("station-ai-turret-component-name", ("name", Name(ent)), ("address", deviceNetwork.Address));

            RaiseLocalEvent(ai, ref ev);
        }
    }

    public override bool SetVisionEnabled(Entity<StationAiVisionComponent> entity, bool enabled, bool announce = false)
    {
        if (!base.SetVisionEnabled(entity, enabled, announce))
            return false;

        if (announce)
            AnnounceSnip(entity.Owner);

        return true;
    }

    public override bool SetWhitelistEnabled(Entity<StationAiWhitelistComponent> entity, bool enabled, bool announce = false)
    {
        if (!base.SetWhitelistEnabled(entity, enabled, announce))
            return false;

        if (announce)
            AnnounceSnip(entity.Owner);

        return true;
    }

    private void AnnounceSnip(EntityUid uid)
    {
        var xform = Transform(uid);

        if (!TryComp(xform.GridUid, out MapGridComponent? grid))
            return;

        var ais = GetStationAIs(xform.GridUid.Value);

        foreach (var ai in ais)
        {
            if (!StationAiCanDetectWireSnipping(ai))
                continue;

            var ev = new ChatNotificationEvent(_aiWireSnippedChatNotificationPrototype, uid);

            var tile = Maps.LocalToTile(xform.GridUid.Value, grid, xform.Coordinates);
            ev.SourceNameOverride = tile.ToString();

            RaiseLocalEvent(ai, ref ev);
        }
    }

    private bool StationAiCanDetectWireSnipping(EntityUid uid)
    {
        // TODO: The ability to detect snipped AI interaction wires
        // should be a MALF ability and/or a purchased upgrade rather
        // than something available to the station AI by default.
        // When these systems are added, add the appropriate checks here.

        return false;
    }

    public HashSet<EntityUid> GetStationAIs(EntityUid gridUid)
    {
        _stationAiCores.Clear();
        _lookup.GetChildEntities(gridUid, _stationAiCores);

        var hashSet = new HashSet<EntityUid>();

        foreach (var stationAiCore in _stationAiCores)
        {
            if (!TryGetHeld((stationAiCore, stationAiCore.Comp), out var insertedAi))
                continue;

            hashSet.Add(insertedAi.Value);
        }

        return hashSet;
    }

    // Starlight - start
    public bool AddTag(StationAiVisionComponent stationAiVisionComponent, string tag) => stationAiVisionComponent.Tags.Add(tag);

    public bool RemoveTag(StationAiVisionComponent stationAiVisionComponent, string tag) => stationAiVisionComponent.Tags.Remove(tag);
    // Starlight - end
}
