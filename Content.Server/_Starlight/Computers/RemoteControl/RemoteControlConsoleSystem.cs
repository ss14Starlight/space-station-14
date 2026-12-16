using System.Collections.Concurrent;
using System.Linq;
using Content.Server._Starlight.Silicons;
using Content.Server._Starlight.TextToSpeech;
using Content.Server.Chat.Systems;
using Content.Server.Construction;
using Content.Server.DeviceLinking.Systems;
using Content.Server.Movement.Systems;
using Content.Server.Popups;
using Content.Server.Wires;
using Content.Shared._Afterlight.Silicons.Borgs;
using Content.Shared._DEN.QuickConstruction.Components;
using Content.Shared._DEN.QuickConstruction.Events;
using Content.Shared._Starlight.Chat;
using Content.Shared._Starlight.Computers.RemoteControl;
using Content.Shared._Starlight.Hands;
using Content.Shared._Starlight.Medical.Body.Events;
using Content.Shared._Starlight.Silicons;
using Content.Shared._Starlight.Silicons.Borgs;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Alert;
using Content.Shared.Atmos.Components;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body.Organ;
using Content.Shared.Chat;
using Content.Shared.Chat.TypingIndicator;
using Content.Shared.CombatMode;
using Content.Shared.Construction;
using Content.Shared.Body.Systems;
using Content.Shared.DeviceLinking;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.DragDrop;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Input;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Mobs;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Power;
using Content.Shared.Power.Components;
using Content.Shared.PowerCell.Components;
using Content.Shared.RCD.Components;
using Content.Shared.RCD.Systems;
using Content.Shared.Shuttles.Components;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.StatusIcon.Components;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Stunnable;
using Content.Shared.UserInterface;
using Content.Shared.Wires;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Server.Containers;
using Robust.Server.GameObjects;
using Robust.Server.GameStates;
using Robust.Server.Player;
using Robust.Shared.Containers;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using static Content.Server.Chat.Systems.ChatSystem;
// Starlight

namespace Content.Server._Starlight.Computers.RemoteControl;

public sealed partial class RemoteControlConsoleSystem : SharedRemoteControlConsoleSystem
{
    private const int PlayerPossessionRemoteControlPower = 50;

    private readonly HashSet<EntityUid> _pendingBorgRefreshes = new();
    private readonly HashSet<(EntityUid Console, EntityUid Chassis)> _pendingRemoteBorgActivations = new();
    private readonly HashSet<(EntityUid UiEntity, Enum UiKey, EntityUid Controller)> _pendingRemoteUiMirrors = new();
    private readonly HashSet<(EntityUid Actor, EntityUid UiEntity, Enum UiKey)> _pendingRemoteUiOpenAttempts = new();
    private readonly HashSet<(EntityUid Console, EntityUid UiEntity, Enum UiKey, EntityUid Controller, EntityUid Remote)>
        _remoteUiMirrors = new();
    private readonly Dictionary<EntityUid, HashSet<EntityUid>> _remoteActionOverrides = new();
    private readonly Dictionary<EntityUid, TimeSpan> _channelChangeAttempts = new();
    private readonly Dictionary<EntityUid, (EntityUid RemoteEntity, Dictionary<AlertKey, AlertState> Alerts)>
        _remoteAlertStateSnapshots = new();
    private static readonly TimeSpan _remoteAlertStateSyncInterval = TimeSpan.FromSeconds(1);
    private TimeSpan _nextRemoteAlertStateSync;

    private readonly Dictionary<EntityUid, (EntityUid Storage, EntityUid Controller, EntityUid Remote)>
        _remoteStorageUiActors = new();
    private readonly Dictionary<EntityUid, (EntityUid RemoteEntity, bool IsPilotingShuttle)>
        _remoteShuttlePilotStateSnapshots = new();

    private readonly ConcurrentDictionary<(EntityUid UiEntity, Enum UiKey, EntityUid Actor), byte>
        _remoteUiRangeOverrideActors = new();
    private readonly Dictionary<(EntityUid UiEntity, Enum UiKey), RemoteUiInteractionRangeOverride>
        _remoteUiInteractionRangeOverrides = new();

    private sealed record RemoteUiInteractionRangeOverride(
        InterfaceData OverrideData,
        InterfaceData OriginalData,
        EntityUid Controller,
        EntityUid Remote);

    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private ActivatableUISystem _activatableUi = default!;
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private SharedBorgSystem _borg = default!;
    [Dependency] private ContainerSystem _container = default!;
    [Dependency] private DeviceLinkSystem _deviceLink = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private ItemToggleSystem _itemToggle = default!;
    [Dependency] private SharedMoverController _mover = default!;
    [Dependency] private SharedRemoteControlConsoleSystem _sharedRemoteControl = default!;
    [Dependency] private RemoteControlBrainSystem _remoteControlBrains = default!;
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private PullController _pullController = default!;
    [Dependency] private PvsOverrideSystem _pvsOverride = default!;
    [Dependency] private TTSSystem _tts = default!;

    [Dependency] private SharedStorageSystem _storage = default!;
    [Dependency] private WiresSystem _wires = default!;

    // Dependency fields not read only. Ignore IDE0044.
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private SharedViewSubscriberSystem _viewSubscriber = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeAllEvent<HeavyAttackEvent>(OnRemoteHeavyAttack);
        SubscribeAllEvent<TypingChangedEvent>(OnRemoteControllerTypingChanged);
        Subs.BuiEvents<RemoteControlConsoleComponent>(RemoteControlUIKey.Key,
            subs =>
            {
                subs.Event<RemoteControlCloseQuickConstructionMessage>(OnRemoteCloseQuickConstruction);
                subs.Event<RemoteControlDragDropMessage>(OnRemoteDragDrop);
                subs.Event<RemoteControlBuildConstructionMessage>(OnRemoteBuildConstruction);
                subs.Event<RemoteControlBuildItemConstructionMessage>(OnRemoteBuildItemConstruction);
                subs.Event<RemoteControlOpenSettingsMessage>(OnOpenSettings);
            });
        Subs.BuiEvents<RemoteControlConsoleComponent>(RemoteControlSettingsUIKey.Key,
            subs => subs.Event<RemoteControlSetChannelMessage>(OnSetRemoteControlChannel));
        CommandBinds.Builder
            .BindBefore(ContentKeyFunctions.ToggleKnockdown,
                new RemoteToggleKnockdownInputCmdHandler(this),
                typeof(SharedStunSystem))
            .Register<RemoteControlConsoleSystem>();
        _playerManager.PlayerStatusChanged += OnPlayerStatusChanged;
        _hands.OnHandSetActive += OnHandSetActive;
    }

    [SubscribeLocalEvent]
    private void OnRemoteControlConsoleInit(EntityUid uid, RemoteControlConsoleComponent component, ComponentInit args)
        => _deviceLink.EnsureSourcePorts(uid, RemoteControlConsoleComponent.RemoteControlPort);

    [SubscribeLocalEvent]
    private void OnRemoteControlConsoleMapInit(Entity<RemoteControlConsoleComponent> entity, ref MapInitEvent args)
    {
        if (!TryComp<DeviceLinkSourceComponent>(entity.Owner, out var source))
            return;

        var linkedSinks = _deviceLink.GetLinkedSinks((entity.Owner, source), RemoteControlConsoleComponent.RemoteControlPort);
        foreach (var sinkUid in linkedSinks)
        {
            if (!_deviceLink.GetLinks(entity.Owner, sinkUid, source).Contains((
                    RemoteControlConsoleComponent.RemoteControlPort,
                    RemoteControlBrainComponent.ControllablePort))
                || !TryComp<RemoteControlBrainComponent>(sinkUid, out var brain))
                continue;

            CopyRemoteControlChannelAndDisconnect(entity.Owner, entity.Comp, sinkUid, brain);
        }
    }

    [SubscribeLocalEvent]
    private void OnRemoteControlConsoleNewLink(EntityUid uid, RemoteControlConsoleComponent component, NewLinkEvent args)
    {
        if (args.Source != uid
            || args.SourcePort != RemoteControlConsoleComponent.RemoteControlPort
            || args.SinkPort != RemoteControlBrainComponent.ControllablePort
            || !TryComp<RemoteControlBrainComponent>(args.Sink, out var brain))
            return;

        CopyRemoteControlChannelAndDisconnect(uid, component, args.Sink, brain);
    }

    private void CopyRemoteControlChannelAndDisconnect(
        EntityUid consoleUid,
        RemoteControlConsoleComponent console,
        EntityUid brainUid,
        RemoteControlBrainComponent brain)
    {
        if (!_remoteControlBrains.TryGetBrain(brain.Channel, out var registeredBrain)
            || registeredBrain != brainUid)
            return;

        console.Channel = brain.Channel;
        Dirty(consoleUid, console);
        SetRemoteBrain((consoleUid, console), brainUid);
        Timer.Spawn(TimeSpan.FromMilliseconds(1), () =>
        {
            if (TerminatingOrDeleted(consoleUid)
                || TerminatingOrDeleted(brainUid)
                || !TryComp<DeviceLinkSourceComponent>(consoleUid, out var source)
                || !_deviceLink.GetLinks(consoleUid, brainUid, source).Contains((
                    RemoteControlConsoleComponent.RemoteControlPort,
                    RemoteControlBrainComponent.ControllablePort)))
                return;

            _deviceLink.ToggleLink(null, consoleUid, brainUid,
                RemoteControlConsoleComponent.RemoteControlPort,
                RemoteControlBrainComponent.ControllablePort);
        });
    }

    [SubscribeLocalEvent]
    private void OnRemotePowerCellInserted(Entity<PowerCellComponent> cell, ref EntGotInsertedIntoContainerMessage args)
    {
        if (!TryComp<PowerCellSlotComponent>(args.Container.Owner, out var slot)
            || args.Container.ID != slot.CellSlotId
            || !HasComp<BorgChassisComponent>(args.Container.Owner))
            return;

        QueueRemoteBorgActivation(args.Container.Owner);
    }

    [SubscribeLocalEvent]
    private void OnRemoteBorgBatteryStateChanged(Entity<BatteryComponent> battery, ref BatteryStateChangedEvent args)
    {
        if (!TryGetPowerCellBorg(battery.Owner, out var chassis))
            return;

        if (args.NewState == BatteryState.Empty)
        {
            RemovePendingRemoteBorgActivations(chassis);
            return;
        }

        QueueRemoteBorgActivation(chassis);
    }

    private bool TryGetPowerCellBorg(EntityUid cell, out EntityUid chassis)
    {
        chassis = default;
        return _container.TryGetContainingContainer(cell, out var container)
                && TryComp<PowerCellSlotComponent>(container.Owner, out var slot)
                && container.ID == slot.CellSlotId
                && TryComp<BorgChassisComponent>(container.Owner, out _)
                && (chassis = container.Owner) != default;
    }

    private void QueueRemoteBorgActivation(EntityUid chassis)
    {
        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if (console.Controller is not null
                && _sharedRemoteControl.TryGetRemoteEntity((consoleUid, console), out var remoteEntity)
                && remoteEntity == chassis)
                _pendingRemoteBorgActivations.Add((consoleUid, chassis));
        }
    }

    private void RemovePendingRemoteBorgActivations(EntityUid chassis)
        => _pendingRemoteBorgActivations.RemoveWhere(pending => pending.Chassis == chassis);

    private void UpdatePendingRemoteBorgActivations()
    {
        foreach (var pending in _pendingRemoteBorgActivations.ToArray())
        {
            if (!TryComp<RemoteControlConsoleComponent>(pending.Console, out var console)
                || console.Controller is null
                || !_sharedRemoteControl.TryGetRemoteEntity((pending.Console, console), out var remoteEntity)
                || remoteEntity != pending.Chassis
                || !TryComp<BorgChassisComponent>(pending.Chassis, out var chassis))
            {
                _pendingRemoteBorgActivations.Remove(pending);
                continue;
            }

            if (chassis.Active || TryActivateRemoteBorg(console, pending.Chassis))
                _pendingRemoteBorgActivations.Remove(pending);
        }
    }

    [SubscribeLocalEvent]
    private void OnRemoteInventoryChanged(RemoteControlInventoryChangedEvent args)
        => RefreshRemoteConsoleStates(args.Actor);

    [SubscribeLocalEvent]
    private void OnToyRemoteDropped(Entity<RemoteControlConsoleComponent> entity, ref DroppedEvent args)
    {
        if (entity.Comp.EnableRemoteView
            || !TryComp<ItemToggleComponent>(entity.Owner, out var toggle)
            || !toggle.Activated)
            return;

        _itemToggle.TryDeactivate((entity.Owner, toggle), args.User, false, false);
    }

    [SubscribeLocalEvent]
    private void OnToyRemoteActivateAttempt(Entity<RemoteControlConsoleComponent> entity,
        ref ItemToggleActivateAttemptEvent args)
    {
        if (entity.Comp.EnableRemoteView)
            return;

        if (args.User is not { } user
            || entity.Comp.Controller is not null
            || !_actionBlocker.CanConsciouslyPerformAction(user))
        {
            args.Cancelled = true;
            return;
        }

        if (_sharedRemoteControl.TryGetRemoteEntity((entity.Owner, entity.Comp), out var remoteEntity)
            && !CanRemoteControlTarget(entity.Owner, remoteEntity, user, entity.Comp))
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnToyRemoteToggled(Entity<RemoteControlConsoleComponent> entity, ref ItemToggledEvent args)
    {
        if (entity.Comp.EnableRemoteView)
            return;

        if (args.Activated)
        {
            if (args.User is not { } controller
                || entity.Comp.Controller is not null)
                return;

            entity.Comp.Users.Add(controller);
            _ui.OpenUi((entity.Owner, null), RemoteControlSettingsUIKey.Key, controller);

            if (!_sharedRemoteControl.TryGetRemoteEntity((entity.Owner, entity.Comp), out var remoteEntity))
                return;

            if (!SetController(entity.Owner, entity.Comp, controller, remoteEntity, false))
            {
                RemoveRemoteUser(entity.Owner, entity.Comp, controller);
                DeactivateToyRemote(entity.Owner, entity.Comp, controller);
            }

            return;
        }

        if (entity.Comp.Controller is not { } activeController)
        {
            foreach (var user in entity.Comp.Users.ToArray())
            {
                RemoveRemoteUser(entity.Owner, entity.Comp, user);
                _ui.CloseUi((entity.Owner, null), RemoteControlSettingsUIKey.Key, user);
            }

            if (args.User is { } requestingUser)
                _ui.CloseUi((entity.Owner, null), RemoteControlSettingsUIKey.Key, requestingUser);

            return;
        }

        if (!_sharedRemoteControl.TryGetRemoteEntity((entity.Owner, entity.Comp), out var controlledEntity))
            return;

        SetController(entity.Owner, entity.Comp, null, controlledEntity, false);
        RemoveRemoteUser(entity.Owner, entity.Comp, activeController);
        _ui.CloseUi((entity.Owner, null), RemoteControlSettingsUIKey.Key, activeController);
    }

    public override void Shutdown()
    {
        CommandBinds.Unregister<RemoteControlConsoleSystem>();
        _playerManager.PlayerStatusChanged -= OnPlayerStatusChanged;
        _hands.OnHandSetActive -= OnHandSetActive;
        base.Shutdown();
    }

    private void OnHandSetActive(Entity<HandsComponent>? entity)
    {
        if (entity is not { } hands)
            return;

        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if (console.Controller is null
                || !_sharedRemoteControl.TryGetRemoteEntity((consoleUid, console), out var remoteEntity)
                || remoteEntity != hands.Owner)
                continue;

            if (_hands.GetActiveItem((hands.Owner, hands.Comp)) is { } activeItem
                && HasComp<QuickConstructableComponent>(activeItem)
                && _ui.IsUiOpen(activeItem, QuickConstructionUiKey.Key, hands.Owner))
                _ui.CloseUi(activeItem, QuickConstructionUiKey.Key, hands.Owner);

            RefreshRemoteState(consoleUid, console, remoteEntity);
        }
    }

    private void RefreshRemoteContainerState(EntityUid containerOwner)
        => RefreshRemoteConsoleStates(containerOwner);

    [SubscribeLocalEvent]
    private void OnRemoteContainerInserted(EntGotInsertedIntoContainerMessage args)
    {
        if (HasComp<RemoteControlBrainComponent>(args.Entity)
            && (args.Container.ID == "borg_brain"
                || (TryComp<BorgChassisComponent>(args.Container.Owner, out var chassis)
                    && args.Container == chassis.BrainContainer)))
            SetRemoteControlInterfaceTarget(args.Container.Owner, args.Entity);

        RefreshRemoteContainerState(args.Container.Owner);
    }

    [SubscribeLocalEvent]
    private void OnRemoteBrainInserted(Entity<RemoteControlBrainComponent> brain,
        ref EntGotInsertedIntoContainerMessage args)
    {
        if (!TryComp<BorgChassisComponent>(args.Container.Owner, out var chassis)
            || args.Container != chassis.BrainContainer)
            return;

        UpdateRemoteControlledAppearance(brain.Owner);
        UpdateRemoteControlledAppearance(args.Container.Owner);
    }

    [SubscribeLocalEvent]
    private void OnRemoteContainerRemoved(EntGotRemovedFromContainerMessage args)
        => RefreshRemoteContainerState(args.Container.Owner);

    [SubscribeLocalEvent]
    private void OnRemoteBrainAddedToBody(Entity<RemoteControlBrainComponent> brain,
        ref OrganAddedToBodyEvent args)
    {
        if (!_container.TryGetContainingContainer(brain.Owner, out var container)
            || container.Owner != args.Part
            || container.ID != SharedBodySystem.GetOrganContainerId("brain"))
            return;

        SetRemoteControlInterfaceTarget(args.Body, brain.Owner);
        RefreshRemoteContainerState(args.Body);
    }

    [SubscribeLocalEvent]
    private void OnRemoteBrainRemovedFromBody(Entity<RemoteControlBrainComponent> brain,
        ref OrganRemovedFromBodyEvent args)
    {
        if (!RemoveRemoteControlInterfaceTarget(args.OldBody, brain.Owner))
            return;

        CleanupRemoteBrainRemoval(args.OldBody, brain.Owner);
    }

    [SubscribeLocalEvent]
    private void OnRemoteBorgModuleSelected(Entity<SelectableBorgModuleComponent> module,
        ref BorgModuleSelectedEvent args)
        => _pendingBorgRefreshes.Add(args.Chassis);

    [SubscribeLocalEvent]
    private void OnRemoteBorgModuleUnselected(Entity<SelectableBorgModuleComponent> module,
        ref BorgModuleUnselectedEvent args)
        => _pendingBorgRefreshes.Add(args.Chassis);

    [SubscribeLocalEvent]
    private void OnRemoteBorgModuleInstalled(Entity<BorgModuleComponent> module, ref BorgModuleInstalledEvent args)
        => _pendingBorgRefreshes.Add(args.ChassisEnt);

    [SubscribeLocalEvent]
    private void OnRemoteBorgModuleUninstalled(Entity<BorgModuleComponent> module, ref BorgModuleUninstalledEvent args)
        => _pendingBorgRefreshes.Add(args.ChassisEnt);

    [SubscribeLocalEvent]
    private void OnRemoteBorgTypeSelected(Entity<BorgSwitchableTypeComponent> borg, ref AfterBorgTypeSelectEvent args)
        => _pendingBorgRefreshes.Add(borg.Owner);

    [SubscribeLocalEvent]
    private void OnRemoteBrainRemoved(Entity<RemoteControlBrainComponent> brain,
        ref EntGotRemovedFromContainerMessage args)
    {
        var target = args.Container.Owner;
        if (!RemoveRemoteControlInterfaceTarget(target, brain.Owner))
        {
            if (!TryComp<OrganComponent>(brain.Owner, out var organ)
                || organ.Body is not { } body
                || !RemoveRemoteControlInterfaceTarget(body, brain.Owner))
                return;

            target = body;
        }

        CleanupRemoteBrainRemoval(target, brain.Owner);
    }

    private void CleanupRemoteBrainRemoval(EntityUid target, EntityUid brain)
    {
        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if (console.RemoteBrain != brain)
                continue;

            Entity<RemoteControlConsoleComponent> consoleEntity = new(consoleUid, console);
            if (console.Controller is { } controller)
                CloseMirroredStorageUis(consoleUid, controller);

            if (!TerminatingOrDeleted(target))
                SetRemoteTypingState(target, TypingIndicatorState.None);
            if (!TerminatingOrDeleted(target) && HasComp<RemoteControlControlledComponent>(target))
                SetRemoteControlNpcState(target, false);
            CleanupUsers(consoleEntity, target, false, false);

            if (TerminatingOrDeleted(brain))
            {
                if (!TerminatingOrDeleted(consoleUid))
                    SetDisconnectedState(consoleUid);
            }
            else
            {
                foreach (var user in console.Users)
                    if (_playerManager.TryGetSessionByEntity(user, out var session))
                        _viewSubscriber.AddViewSubscriber(brain, session);

                RefreshRemoteState(consoleUid, console, brain);
            }

            Dirty(consoleEntity);
        }

        UpdateRemoteControlledAppearance(target);
        UpdateRemoteControlledAppearance(brain);
    }

    private void SetRemoteControlInterfaceTarget(EntityUid target, EntityUid brain)
    {
        var targetComponent = EnsureComp<RemoteControlInterfaceTargetComponent>(target);
        if (targetComponent.RemoteBrain == brain)
            return;

        targetComponent.RemoteBrain = brain;
        Dirty(target, targetComponent);

        if (!TryComp<RemoteControlBrainComponent>(brain, out var remoteBrain) || !remoteBrain.StationAiOnly)
            return;

        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if (console.RemoteBrain != brain)
                continue;

            foreach (var user in console.Users)
            {
                if (!_playerManager.TryGetSessionByEntity(user, out var session))
                    continue;

                RemoveRemotePvsOverrides(brain, user, session);
                _viewSubscriber.RemoveViewSubscriber(brain, session);
                AddRemotePvsOverrides(target, user, session);
                _viewSubscriber.AddViewSubscriber(target, session);
            }

            if (console.Controller is not { } controller)
                continue;

            SetController(consoleUid, console, null, brain, false, keepToyActive: true);
            if (!SetController(consoleUid, console, controller, target, false))
                DeactivateToyRemote(consoleUid, console, controller);
        }
    }

    private bool RemoveRemoteControlInterfaceTarget(EntityUid target, EntityUid brain)
    {
        if (!TryComp<RemoteControlInterfaceTargetComponent>(target, out var targetComponent)
            || targetComponent.RemoteBrain != brain)
            return false;

        RemComp<RemoteControlInterfaceTargetComponent>(target);
        return true;
    }

    private bool IsRemoteControlBrainInstalledInTarget(EntityUid target, EntityUid brain)
        => (TryComp<OrganComponent>(brain, out var organ)
            && organ.Body == target)
            || (_container.TryGetContainingContainer(brain, out var container)
                && container.Owner == target);

    private void RefreshRemoteConsoleStates(EntityUid remoteEntity)
    {
        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if ((console.Users.Count == 0 && console.Controller is null)
                || !_sharedRemoteControl.TryGetRemoteEntity((consoleUid, console), out var connectedEntity)
                || connectedEntity != remoteEntity)
                continue;

            RefreshRemoteState(consoleUid, console, remoteEntity);
        }
    }

    [SubscribeLocalEvent]
    private void OnRemoteConsoleStartup(Entity<RemoteControlConsoleComponent> entity, ref ComponentStartup args)
    {
        if (entity.Comp.Channel is { } channel && _remoteControlBrains.TryGetBrain(channel, out var brain))
            SetRemoteBrain(entity, brain);

        UpdateSettingsUiState(entity.Owner, entity.Comp);
    }

    [SubscribeLocalEvent]
    private void OnRemoteBrainChannelRegistered(RemoteControlBrainChannelRegisteredEvent args)
    {
        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if (console.Channel != args.Channel)
                continue;

            SetRemoteBrain((consoleUid, console), args.Brain);
        }

        if (!TryComp<RemoteControlBrainComponent>(args.Brain, out var brain)
            || brain.Channel != args.Channel)
            return;

        var linkedQuery = EntityQueryEnumerator<RemoteControlConsoleComponent, DeviceLinkSourceComponent>();
        while (linkedQuery.MoveNext(out var consoleUid, out var console, out var source))
        {
            if (!_deviceLink.GetLinks(consoleUid, args.Brain, source).Contains((
                    RemoteControlConsoleComponent.RemoteControlPort,
                    RemoteControlBrainComponent.ControllablePort)))
                continue;

            CopyRemoteControlChannelAndDisconnect(consoleUid, console, args.Brain, brain);
        }
    }

    [SubscribeLocalEvent]
    private void OnRemoteBrainChannelUnregistered(RemoteControlBrainChannelUnregisteredEvent args)
    {
        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if (console.RemoteBrain != args.Brain)
                continue;

            SetRemoteBrain((consoleUid, console), null);
        }
    }

    private void OnOpenSettings(EntityUid uid, RemoteControlConsoleComponent component,
        RemoteControlOpenSettingsMessage args)
    {
        if (!CanUseConsole(uid, component, args.Actor)
            || !component.Users.Contains(args.Actor)
            || !_ui.IsUiOpen((uid, null), RemoteControlUIKey.Key, args.Actor))
            return;

        _ui.OpenUi((uid, null), RemoteControlSettingsUIKey.Key, args.Actor);
    }

    [SubscribeLocalEvent]
    private void OnOpenScreen(EntityUid uid, RemoteControlConsoleComponent component,
        RemoteControlOpenScreenMessage args)
    {
        if (!args.UiKey.Equals(RemoteControlSettingsUIKey.Key)
            || !CanUseConsole(uid, component, args.Actor)
            || !component.EnableRemoteView
            || !_ui.HasUi(uid, RemoteControlUIKey.Key)
            || !_ui.IsUiOpen((uid, null), RemoteControlSettingsUIKey.Key, args.Actor))
            return;

        _ui.OpenUi((uid, null), RemoteControlUIKey.Key, args.Actor);
    }

    private void OnSetRemoteControlChannel(EntityUid uid, RemoteControlConsoleComponent component,
        RemoteControlSetChannelMessage args)
    {
        if (!CanUseConsole(uid, component, args.Actor)
            || !_ui.IsUiOpen((uid, null), RemoteControlSettingsUIKey.Key, args.Actor))
            return;

        var now = _gameTiming.CurTime;
        if (_channelChangeAttempts.TryGetValue(uid, out var lastAttempt)
            && now - lastAttempt < TimeSpan.FromSeconds(1))
        {
            UpdateSettingsUiState(uid, component, string.Empty);
            return;
        }

        _channelChangeAttempts[uid] = now;

        int? channel = null;
        if (args.Channel is { Length: > 0 } requestedChannel)
        {
            if (!RemoteControlChannel.TryParse(requestedChannel, out var parsedChannel))
            {
                UpdateSettingsUiState(uid, component, Loc.GetString("remote-control-settings-invalid-channel"));
                return;
            }

            channel = parsedChannel;
        }

        component.Channel = channel;
        Dirty(uid, component);

        var brain = channel is { } requestedChannelValue
                    && _remoteControlBrains.TryGetBrain(requestedChannelValue, out var foundBrain)
            ? foundBrain
            : (EntityUid?) null;
        SetRemoteBrain((uid, component), brain);
    }

    private void SetRemoteBrain(Entity<RemoteControlConsoleComponent> entity, EntityUid? brain)
    {
        if (entity.Comp.RemoteBrain == brain)
        {
            UpdateSettingsUiState(entity.Owner, entity.Comp);
            return;
        }

        if (entity.Comp.RemoteBrain is not null
            && _sharedRemoteControl.TryGetRemoteEntity((entity.Owner, entity.Comp), out var oldRemoteEntity))
        {
            CleanupUsers(entity, oldRemoteEntity, false, keepToyActive: true);
            if (!TerminatingOrDeleted(oldRemoteEntity))
                SetRemoteTypingState(oldRemoteEntity, TypingIndicatorState.None);
        }

        entity.Comp.RemoteBrain = brain;
        Dirty(entity);

        if (!_sharedRemoteControl.TryGetRemoteEntity((entity.Owner, entity.Comp), out var remoteEntity)
            || TerminatingOrDeleted(remoteEntity))
        {
            SetDisconnectedState(entity.Owner);
            UpdateSettingsUiState(entity.Owner, entity.Comp);
            return;
        }

        foreach (var user in entity.Comp.Users)
            if (_playerManager.TryGetSessionByEntity(user, out var session))
                _viewSubscriber.AddViewSubscriber(remoteEntity, session);

        TryStartToyRemoteControl(entity, remoteEntity);
        RefreshRemoteState(entity.Owner, entity.Comp, remoteEntity);
        UpdateSettingsUiState(entity.Owner, entity.Comp);
    }

    private void TryStartToyRemoteControl(Entity<RemoteControlConsoleComponent> entity, EntityUid remoteEntity)
    {
        if (entity.Comp.EnableRemoteView
            || entity.Comp.Controller is not null
            || !TryComp<ItemToggleComponent>(entity.Owner, out var toggle)
            || !toggle.Activated)
            return;

        foreach (var user in entity.Comp.Users)
        {
            if (!_actionBlocker.CanConsciouslyPerformAction(user))
                continue;

            if (SetController(entity.Owner, entity.Comp, user, remoteEntity, false))
                return;

            RemoveRemoteUser(entity.Owner, entity.Comp, user);
            DeactivateToyRemote(entity.Owner, entity.Comp, user);
            return;
        }
    }

    private void UpdateSettingsUiState(EntityUid uid, RemoteControlConsoleComponent component, string? error = null)
    {
        if (!HasComp<UserInterfaceComponent>(uid))
            return;

        var connected = component.RemoteBrain is { } brain
                        && HasComp<RemoteControlBrainComponent>(brain)
                        && _sharedRemoteControl.TryGetRemoteEntity((uid, component), out _)
                        && !TerminatingOrDeleted(brain);
        var channel = component.Channel is { } value && RemoteControlChannel.IsValid(value)
            ? RemoteControlChannel.Format(value)
            : string.Empty;

        _ui.SetUiState(uid, RemoteControlSettingsUIKey.Key,
            new RemoteControlSettingsBuiState
            {
                Channel = channel,
                Connected = connected,
                ControlAvailable = connected
                    && (component.EnableRemoteView
                        || !TryComp<ItemToggleComponent>(uid, out var toggle)
                        || toggle.Activated),
                CanOpenScreen = component.EnableRemoteView && _ui.HasUi(uid, RemoteControlUIKey.Key),
                Controller = component.Controller is { } controller ? GetNetEntity(controller) : null,
                Error = error
            });
    }

    private bool CanUseConsole(EntityUid uid, RemoteControlConsoleComponent component, EntityUid actor)
        => (!component.OwnerOnly || uid == actor)
            && (component.RequiredAction is not { } requiredAction
                || _actions.GetActions(actor).Any(action =>
                    MetaData(action.Owner).EntityPrototype?.ID == requiredAction.Id));

    [SubscribeLocalEvent]
    private void OnUiOpen(EntityUid uid, RemoteControlConsoleComponent component, BoundUIOpenedEvent args)
    {
        if (!args.UiKey.Equals(RemoteControlSettingsUIKey.Key)
            && !args.UiKey.Equals(RemoteControlUIKey.Key))
            return;

        if (!CanUseConsole(uid, component, args.Actor))
        {
            _ui.CloseUi((uid, null), args.UiKey, args.Actor);
            return;
        }

        if (args.UiKey.Equals(RemoteControlSettingsUIKey.Key))
        {
            UpdateSettingsUiState(uid, component);
            return;
        }

        var user = args.Actor;

        var newUser = component.Users.Add(user);
        UpdateSettingsUiState(uid, component);

        if (!_sharedRemoteControl.TryGetRemoteEntity((uid, component), out var remoteEntity))
        {
            SetDisconnectedState(uid);
            return;
        }

        if (newUser && _playerManager.TryGetSessionByEntity(user, out var session))
        {
            AddRemotePvsOverrides(remoteEntity, user, session);
            _viewSubscriber.AddViewSubscriber(remoteEntity, session);
        }

        if (component.Controller is null
            && !_ui.IsUiOpen((uid, null), RemoteControlSettingsUIKey.Key, user)
            && _actionBlocker.CanConsciouslyPerformAction(user))
            SetController(uid, component, user, remoteEntity);

        var actionEntities = component.EnableRemoteView
            ? GetRemoteActionEntities(remoteEntity)
            : new HashSet<EntityUid>();
        var quickConstructionItem = component.EnableRemoteView ? GetRemoteQuickConstructionItem(remoteEntity) : null;

        _ui.SetUiState(uid, RemoteControlUIKey.Key,
            new RemoteControlConsoleBuiState
            {
                Connected = true,
                EnableRemoteView = component.EnableRemoteView,
                RemoteEntity = GetNetEntity(remoteEntity),
                RemoteEntityIsPilotingShuttle = IsRemoteEntityPilotingShuttle(remoteEntity),
                Controller = component.Controller is { } controller ? GetNetEntity(controller) : null,
                Actions = GetRemoteActions(actionEntities),
                SelectedAction = component.EnableRemoteView ? GetSelectedRemoteAction(remoteEntity) : null,
                QuickConstructionItem = quickConstructionItem is { } item ? GetNetEntity(item) : null,
                Hands =
                    component.EnableRemoteView
                        ? GetRemoteHands(remoteEntity)
                        : Array.Empty<RemoteControlHandState>(),
                Inventory = component.EnableRemoteView
                    ? GetRemoteInventory(remoteEntity)
                    : Array.Empty<RemoteControlInventorySlotState>(),
                Alerts = UpdateRemoteAlertStateSnapshot(uid, component, remoteEntity)
            });
    }

    [SubscribeLocalEvent(before: [typeof(ActivatableUISystem)])]
    private void OnStationAiActivateBorgInterface(
        Entity<BorgChassisComponent> chassis,
        ref ActivateInWorldEvent args)
    {
        if (args.Handled
            || !args.Complex
            || args.User != chassis.Owner
            || args.Target != chassis.Owner
            || !_sharedRemoteControl.TryGetControllerForRemoteEntity(chassis.Owner, out var controller)
            || !_playerManager.TryGetSessionByEntity(controller, out var session)
            || !CanStationAiUseBorgUi(controller, chassis.Owner))
            return;

        _ui.OpenUi(chassis.Owner, BorgUiKey.Key, session);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnAIRemoteControl(EntityUid uid, StationAIShuntableComponent shuntable,
        AIRemoteControlActionEvent args)
    {
        if (args.Handled
            || !_actionBlocker.CanConsciouslyPerformAction(uid)
            || !TryComp<RemoteControlConsoleComponent>(uid, out var console)
            || !_playerManager.TryGetSessionByEntity(uid, out var session)
            || (console.Controller is { } controller && controller != uid))
            return;

        var remoteBrain = args.Target;
        if (TryComp<RemoteControlInterfaceTargetComponent>(args.Target, out var interfaceTarget))
        {
            if (interfaceTarget.RemoteBrain is not { } brain
                || !HasComp<RemoteControlBrainComponent>(brain)
                || !IsRemoteControlBrainInstalledInTarget(args.Target, brain))
                return;

            remoteBrain = brain;
        }
        else if (!HasComp<RemoteControlBrainComponent>(remoteBrain))
        {
            return;
        }

        var previousBrain = console.RemoteBrain;
        var consoleEntity = (uid, console);
        var hasPreviousRemote = _sharedRemoteControl.TryGetRemoteEntity(consoleEntity, out var previousRemote);
        console.RemoteBrain = remoteBrain;
        if (hasPreviousRemote
            && _sharedRemoteControl.TryGetRemoteEntity(consoleEntity, out var newRemote)
            && previousRemote != newRemote)
        {
            console.RemoteBrain = previousBrain;
            if (console.Controller is not null)
                SetController(uid, console, null, previousRemote, false);

            CleanupUsers((uid, console), previousRemote, false);
            console.RemoteBrain = remoteBrain;
        }

        if (!_sharedRemoteControl.TryGetRemoteEntity(consoleEntity, out var remoteEntity))
        {
            console.RemoteBrain = null;
            console.Channel = null;
            Dirty(uid, console);
            UpdateSettingsUiState(uid, console);
            return;
        }

        console.Channel = TryComp<RemoteControlBrainComponent>(remoteBrain, out var brainComponent)
            ? brainComponent.Channel
            : null;
        Dirty(uid, console);
        UpdateSettingsUiState(uid, console);
        if (console.Users.Contains(uid))
        {
            AddRemotePvsOverrides(remoteEntity, uid, session);
            _viewSubscriber.AddViewSubscriber(remoteEntity, session);
            if (console.Controller != uid)
                SetController(uid, console, uid, remoteEntity, false);

            RefreshRemoteState(uid, console, remoteEntity);
        }
        else
            _ui.OpenUi((uid, null), RemoteControlUIKey.Key, session);

        args.Handled = true;
    }

    private void SetDisconnectedState(EntityUid consoleUid)
    {
        _remoteAlertStateSnapshots.Remove(consoleUid);
        _ui.SetUiState(consoleUid, RemoteControlUIKey.Key,
            new RemoteControlConsoleBuiState
            {
                Connected = false,
                RemoteEntity = null,
                Controller = null,
                Actions = Array.Empty<NetEntity>(),
                SelectedAction = null,
                Hands = Array.Empty<RemoteControlHandState>(),
                Inventory = Array.Empty<RemoteControlInventorySlotState>(),
                Alerts = new()
            });
    }

    [SubscribeLocalEvent]
    private void OnControlToggleMessage(EntityUid uid, RemoteControlConsoleComponent component,
        RemoteControlToggleMessage args)
    {
        if (args.UiKey.Equals(RemoteControlUIKey.Key))
            OnToggleControl(uid, component, args);
        else if (args.UiKey.Equals(RemoteControlSettingsUIKey.Key))
            OnSettingsToggleControl(uid, component, args);
    }

    private void OnToggleControl(EntityUid uid, RemoteControlConsoleComponent component,
        RemoteControlToggleMessage args)
    {
        if (!CanUseConsole(uid, component, args.Actor) || !component.Users.Contains(args.Actor))
            return;

        if (component.Controller == args.Actor)
        {
            SetController(uid, component, null,
                _sharedRemoteControl.TryGetRemoteEntity((uid, component), out var controlledRemote)
                    ? controlledRemote
                    : null,
                keepToyActive: args.UiKey.Equals(RemoteControlSettingsUIKey.Key));
            return;
        }

        if (component.Controller != null
            || !_actionBlocker.CanConsciouslyPerformAction(args.Actor)
            || (!component.EnableRemoteView
                && TryComp<ItemToggleComponent>(uid, out var toggle)
                && !toggle.Activated)
            || !_sharedRemoteControl.TryGetRemoteEntity((uid, component), out var remoteEntity))
        {
            UpdateSettingsUiState(uid, component);
            return;
        }

        SetController(uid, component, args.Actor, remoteEntity);
    }

    private void OnSettingsToggleControl(EntityUid uid, RemoteControlConsoleComponent component,
        RemoteControlToggleMessage args)
    {
        if (!CanUseConsole(uid, component, args.Actor)
            || !_ui.IsUiOpen((uid, null), RemoteControlSettingsUIKey.Key, args.Actor))
            return;

        if (component.Users.Add(args.Actor)
            && _sharedRemoteControl.TryGetRemoteEntity((uid, component), out var remoteEntity)
            && _playerManager.TryGetSessionByEntity(args.Actor, out var session))
        {
            AddRemotePvsOverrides(remoteEntity, args.Actor, session);
            _viewSubscriber.AddViewSubscriber(remoteEntity, session);
        }

        OnToggleControl(uid, component, args);
    }

    [SubscribeLocalEvent]
    private void OnRemoteEntityPlayerAttached(PlayerAttachedEvent args)
    {
        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if (console.Controller is not { } controller
                || !_sharedRemoteControl.TryGetRemoteEntity((consoleUid, console), out var remoteEntity)
                || remoteEntity != args.Entity
                || console.RemoteControlPower > PlayerPossessionRemoteControlPower)
                continue;

            PopupRemoteControlMessage(
                Loc.GetString("remote-control-control-taken-over"),
                consoleUid,
                controller,
                console.PreviousRelayEntity);
            SetController(consoleUid, console, null, remoteEntity);
        }
    }

    [SubscribeLocalEvent]
    private void OnStationAiControllerDetached(Entity<StationAiHeldComponent> ai, ref PlayerDetachedEvent args)
        => ReleaseStationAiOnlyControl(ai.Owner);

    [SubscribeLocalEvent]
    private void OnStationAiControllerShutdown(Entity<StationAiHeldComponent> ai, ref ComponentShutdown args)
        => ReleaseStationAiOnlyControl(ai.Owner);

    private void ReleaseStationAiOnlyControl(EntityUid controller)
    {
        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if (console.Controller != controller
                || !RequiresStationAi(console)
                || !_sharedRemoteControl.TryGetRemoteEntity((consoleUid, console), out var remoteEntity))
                continue;

            SetController(consoleUid, console, null, remoteEntity);
        }
    }

    protected override bool TryHandleRemoteBorgTypeAction(
        EntityUid uid,
        RemoteControlConsoleComponent component,
        EntityUid remoteEntity,
        EntityUid actor)
    {
        if (!_playerManager.TryGetSessionByEntity(actor, out var controllerSession)
            || controllerSession == null)
            return false;

        TrackRemoteUiRangeOverrideActor(
            remoteEntity,
            BorgSwitchableTypeUiKey.SelectBorgType,
            actor,
            actor,
            remoteEntity);
        _ui.OpenUi((remoteEntity, null), BorgSwitchableTypeUiKey.SelectBorgType, controllerSession);
        RefreshRemoteState(uid, component, remoteEntity);
        return true;
    }

    private void OnRemoteCloseQuickConstruction(EntityUid uid, RemoteControlConsoleComponent component,
        RemoteControlCloseQuickConstructionMessage args)
    {
        if (!TryGetActionableControlledEntity((uid, component), args.Actor, out var remoteEntity)
            || !TryGetEntity(args.Item, out EntityUid? itemEntity)
            || itemEntity is not { } item
            || !HasComp<QuickConstructableComponent>(item)
            || !TryComp<HandsComponent>(remoteEntity, out var hands)
            || _hands.GetActiveItem((remoteEntity, hands)) != item
            || !_ui.IsUiOpen(item, QuickConstructionUiKey.Key, remoteEntity))
            return;

        _ui.CloseUi((item, null), QuickConstructionUiKey.Key, remoteEntity);
        RefreshRemoteState(uid, component, remoteEntity);
    }

    private void OnRemoteDragDrop(EntityUid uid, RemoteControlConsoleComponent component,
        RemoteControlDragDropMessage args)
    {
        if (!TryGetActionableControlledEntity((uid, component), args.Actor, out var remoteEntity))
            return;

        EntityManager.System<SharedDragDropSystem>().TryPerformDragDrop(
            remoteEntity,
            GetEntity(args.Dragged),
            GetEntity(args.Target));
        RefreshRemoteState(uid, component, remoteEntity);
    }

    private void OnRemoteHeavyAttack(HeavyAttackEvent ev, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } controller
            || !TryComp<RemoteControlControllerComponent>(controller, out var controllerComponent))
            return;

        var melee = EntityManager.System<SharedMeleeWeaponSystem>();
        foreach (var consoleUid in controllerComponent.Consoles)
        {
            if (!TryComp<RemoteControlConsoleComponent>(consoleUid, out var console)
                || !console.EnableRemoteView
                || !TryGetActionableControlledEntity((consoleUid, console), controller, out var remoteEntity)
                || remoteEntity == controller)
                continue;

            if (melee.TryAttemptRemoteHeavyAttack(remoteEntity, ev, args.SenderSession))
                return;
        }
    }

    protected override ICommonSession? GetRemoteControllerSession(EntityUid controller)
        => _playerManager.TryGetSessionByEntity(controller, out var session) ? session : null;

    private async void OnRemoteBuildConstruction(EntityUid uid, RemoteControlConsoleComponent component,
        RemoteControlBuildConstructionMessage args)
    {
        if (!TryGetActionableControlledEntity((uid, component), args.Actor, out var remoteEntity)
            || !_playerManager.TryGetSessionByEntity(args.Actor, out var session))
            return;

        var construction = EntityManager.System<ConstructionSystem>();
        await construction.TryStartStructureConstruction(
            new TryStartStructureConstructionMessage(args.Location, args.PrototypeName, args.Angle, args.Ack),
            remoteEntity,
            session);
    }

    private async void OnRemoteBuildItemConstruction(EntityUid uid, RemoteControlConsoleComponent component,
        RemoteControlBuildItemConstructionMessage args)
    {
        if (!TryGetActionableControlledEntity((uid, component), args.Actor, out var remoteEntity))
            return;

        if (await EntityManager.System<ConstructionSystem>().TryStartItemConstruction(args.PrototypeName, remoteEntity))
            RefreshRemoteState(uid, component, remoteEntity);
    }

    protected override void OpenRemoteStorage(
        EntityUid uid,
        RemoteControlConsoleComponent component,
        EntityUid remoteEntity,
        EntityUid actor,
        string slot)
    {
        if (!TryComp<InventoryComponent>(remoteEntity, out var inventory))
            return;

        if (_inventory.TryGetSlotEntity(remoteEntity, slot, out var item, inventory)
            && item is { } storageItem
            && TryComp<StorageComponent>(storageItem, out var storage))
        {
            var wasOpen = _ui.IsUiOpen(storageItem, StorageComponent.StorageUiKey.Key, remoteEntity);
            _storage.OpenStorageUI(storageItem, remoteEntity, storage, false);

            if (!wasOpen && _ui.IsUiOpen(storageItem, StorageComponent.StorageUiKey.Key, remoteEntity))
                TrackRemoteStorageUi(uid, storageItem, actor, remoteEntity);
        }

        RefreshRemoteState(uid, component, remoteEntity);
    }

    public override bool TryGetControllerForRemoteEntity(EntityUid remoteEntity, out EntityUid controller) =>
        TryFindConsole(remoteEntity, out _, out controller);

    protected override void UpdateUi(EntityUid uid, RemoteControlConsoleComponent component)
    {
        if (TryGetRemoteEntity((uid, component), out var remoteEntity))
            RefreshRemoteState(uid, component, remoteEntity);
    }

    protected override void MovePulledObject(EntityUid remoteEntity, EntityCoordinates coordinates)
        => _pullController.MovePulledObject(new Entity<PullerComponent?>(remoteEntity, null), coordinates);

    protected override void SetRemotePipeLayer(EntityUid item, AtmosPipeLayer pipeLayer)
    {
        if (!TryComp<RCDComponent>(item, out var rcd)
            || (!rcd.IsRpd && !rcd.IsRPLD)
            || rcd.CurrentMode != RpdMode.Free)
            return;

        var selectedLayer = rcd.IsRPLD && pipeLayer > AtmosPipeLayer.Tertiary
            ? AtmosPipeLayer.Tertiary
            : pipeLayer;
        EntityManager.System<RCDSystem>().SetSelectedLayer((item, rcd), selectedLayer);
    }

    [SubscribeLocalEvent]
    private void OnRemoteBorgTypeAction(BorgToggleSelectTypeEvent args)
    {
        var remoteEntity = TryGetControlledEntity(args.Performer, out var controlledEntity)
            ? controlledEntity
            : args.Performer;

        if (!CanRemoteControlledEntityAct(remoteEntity))
            return;

        if (TryOpenRemoteUi<BorgSwitchableTypeComponent>(remoteEntity, BorgSwitchableTypeUiKey.SelectBorgType))
            args.Handled = true;
    }

    private bool TryOpenRemoteUi<TComponent>(EntityUid remoteEntity, Enum uiKey) where TComponent : Component
    {
        if (!TryFindConsole(remoteEntity, out _, out var controller)
            || !TryComp<TComponent>(remoteEntity, out _)
            || !_playerManager.TryGetSessionByEntity(controller, out var session))
            return false;

        TrackRemoteUiRangeOverrideActor(remoteEntity, uiKey, controller, controller, remoteEntity);
        _ui.OpenUi((remoteEntity, null), uiKey, session);
        return true;
    }

    [SubscribeLocalEvent]
    private void OnRemoteUiOpened(Entity<UserInterfaceComponent> entity, ref BoundUIOpenedEvent args)
    {
        _pendingRemoteUiOpenAttempts.Remove((args.Actor, entity.Owner, args.UiKey));

        var hasConsole = TryFindConsole(args.Actor, out var console, out var controller);

        if (!hasConsole)
            return;

        if (args.Actor == controller)
            return;

        if (!_playerManager.TryGetSessionByEntity(controller, out var controllerSession))
            return;

        if (HasComp<QuickConstructableComponent>(entity.Owner))
            return;

        if (TryComp<ActivatableUIComponent>(entity.Owner, out var activatable)
            && activatable.SingleUser
            && activatable.Key?.Equals(args.UiKey) == true
            && activatable.CurrentSingleUser == args.Actor)
            _activatableUi.SetCurrentSingleUser(entity.Owner, controller, activatable);

        if (!_ui.IsUiOpen(entity.Owner, args.UiKey, controller))
        {
            RaiseNetworkEvent(
                new RemoteControlBuiOpenedByRemoteActorEvent(
                    GetNetEntity(entity.Owner),
                    args.UiKey,
                    GetNetEntity(args.Actor)),
                controllerSession.Channel);
        }

        TrackRemoteUiRangeOverrideActor(entity.Owner, args.UiKey, args.Actor, controller, args.Actor);
        TrackRemoteUiRangeOverrideActor(entity.Owner, args.UiKey, controller, controller, args.Actor);
        _pendingRemoteUiMirrors.Add((entity.Owner, args.UiKey, controller));
        _remoteUiMirrors.Add((console.Owner, entity.Owner, args.UiKey, controller, args.Actor));
        if (args.UiKey.Equals(StorageComponent.StorageUiKey.Key))
            TrackRemoteStorageUi(console.Owner, entity.Owner, controller, args.Actor);
    }

    private void TrackRemoteStorageUi(EntityUid console, EntityUid storage, EntityUid controller, EntityUid remote)
        => _remoteStorageUiActors[console] = (storage, controller, remote);

    private void TrackRemoteUiRangeOverrideActor(
        EntityUid uiEntity,
        Enum uiKey,
        EntityUid actor,
        EntityUid controller,
        EntityUid remoteEntity)
    {
        _remoteUiRangeOverrideActors.TryAdd((uiEntity, uiKey, actor), 0);

        if (!TryComp(uiEntity, out TransformComponent? uiXform)
            || !TryComp(controller, out TransformComponent? controllerXform))
            return;

        if (uiXform.MapID == controllerXform.MapID)
            return;

        var key = (uiEntity, uiKey);
        if (_remoteUiInteractionRangeOverrides.ContainsKey(key))
            return;

        if (!_ui.TryGetInterfaceData((uiEntity, null), uiKey, out var interfaceData))
            return;

        var originalData = new InterfaceData(interfaceData);
        var overrideData = new InterfaceData(interfaceData);
        _remoteUiInteractionRangeOverrides.Add(
            key,
            new RemoteUiInteractionRangeOverride(overrideData, originalData, controller, remoteEntity));

        if (overrideData.InteractionRange > 0f)
        {
            // A zero range avoids the engine's cross-map auto-close check; remote control reapplies the original check.
            overrideData.InteractionRange = 0f;
            _ui.SetUi((uiEntity, null), uiKey, overrideData);
        }
    }

    private void UntrackRemoteUiRangeOverrideActor(EntityUid uiEntity, Enum uiKey, EntityUid actor)
    {
        _remoteUiRangeOverrideActors.TryRemove((uiEntity, uiKey, actor), out _);
        _pendingRemoteUiOpenAttempts.Remove((actor, uiEntity, uiKey));

        var key = (uiEntity, uiKey);
        if (!_remoteUiInteractionRangeOverrides.TryGetValue(key, out var rangeOverride)
            || _remoteUiRangeOverrideActors.ContainsKey((uiEntity, uiKey, rangeOverride.Controller))
            || _remoteUiRangeOverrideActors.ContainsKey((uiEntity, uiKey, rangeOverride.Remote)))
            return;

        _remoteUiInteractionRangeOverrides.Remove(key);

        if (rangeOverride.OriginalData.InteractionRange <= 0f
            || TerminatingOrDeleted(uiEntity)
            || !_ui.TryGetInterfaceData((uiEntity, null), uiKey, out var interfaceData)
            || !ReferenceEquals(interfaceData, rangeOverride.OverrideData)
            || interfaceData.InteractionRange != 0f)
            return;

        var restoredData = new InterfaceData(interfaceData)
        {
            InteractionRange = rangeOverride.OriginalData.InteractionRange
        };
        _ui.SetUi((uiEntity, null), uiKey, restoredData);
    }

    [SubscribeLocalEvent]
    private void OnRemoteUiClosed(Entity<UserInterfaceComponent> entity, ref BoundUIClosedEvent args)
    {
        _pendingRemoteUiOpenAttempts.Remove((args.Actor, entity.Owner, args.UiKey));
        UntrackRemoteUiRangeOverrideActor(entity.Owner, args.UiKey, args.Actor);

        if (args.UiKey.Equals(StorageComponent.StorageUiKey.Key))
            foreach (var (trackedConsole, storageUi) in _remoteStorageUiActors.ToArray())
            {
                if (storageUi.Storage != entity.Owner
                    || (storageUi.Controller != args.Actor && storageUi.Remote != args.Actor))
                    continue;

                _remoteStorageUiActors.Remove(trackedConsole);
                _pendingRemoteUiMirrors.Remove((entity.Owner, args.UiKey, storageUi.Controller));
                _remoteUiMirrors.Remove((trackedConsole, entity.Owner, args.UiKey, storageUi.Controller, storageUi.Remote));
                UntrackRemoteUiRangeOverrideActor(entity.Owner, args.UiKey, storageUi.Controller);
                UntrackRemoteUiRangeOverrideActor(entity.Owner, args.UiKey, storageUi.Remote);
            }

        if (HasComp<QuickConstructableComponent>(entity.Owner))
            return;

        if (TryFindConsole(args.Actor, out var controllingConsole, out var controller))
        {
            _pendingRemoteUiMirrors.Remove((entity.Owner, args.UiKey, controller));
            _remoteUiMirrors.Remove((controllingConsole.Owner, entity.Owner, args.UiKey, controller, args.Actor));
            UntrackRemoteUiRangeOverrideActor(entity.Owner, args.UiKey, controller);
            _ui.CloseUi((entity.Owner, null), args.UiKey, controller);
            return;
        }

        if (TryGetControlledEntity(args.Actor, out var remoteEntity))
        {
            if (TryFindConsole(remoteEntity, out var remoteConsole, out _))
            {
                _pendingRemoteUiMirrors.Remove((entity.Owner, args.UiKey, args.Actor));
                _remoteUiMirrors.Remove((remoteConsole.Owner, entity.Owner, args.UiKey, args.Actor, remoteEntity));
            }

            UntrackRemoteUiRangeOverrideActor(entity.Owner, args.UiKey, remoteEntity);
            _ui.CloseUi((entity.Owner, null), args.UiKey, remoteEntity);
        }
    }

    private bool OnRemoteReleasePulledObjectInput(ICommonSession? session, BoundKeyState state)
    {
        if (session?.AttachedEntity is not { Valid: true } actor
            || !TryGetControlledEntity(actor, out var remoteEntity))
            return false;

        if (!CanRemoteControlledEntityAct(remoteEntity))
            return true;

        if (state == BoundKeyState.Down
            && TryComp<PullerComponent>(remoteEntity, out var puller)
            && puller.Pulling is { } pulledEntity)
        {
            _interaction.TryPullObject(remoteEntity, pulledEntity);
        }

        return true;
    }

    private bool OnRemoteToggleKnockdownInput(ICommonSession? session, BoundKeyState state)
    {
        if (session?.AttachedEntity is not { Valid: true } actor
            || !TryGetControlledEntity(actor, out var remoteEntity))
            return false;

        if (state == BoundKeyState.Down && CanRemoteControlledEntityAct(remoteEntity))
            _stun.ToggleKnockdown(remoteEntity);

        return true;
    }

    private sealed class RemoteToggleKnockdownInputCmdHandler(RemoteControlConsoleSystem system) : InputCmdHandler
    {
        public override bool HandleCmdMessage(
            IEntityManager entManager,
            ICommonSession? session,
            IFullInputCmdMessage message) =>
            system.OnRemoteToggleKnockdownInput(session, message.State);
    }

    private sealed class RemoteReleasePulledObjectInputCmdHandler(RemoteControlConsoleSystem system) : InputCmdHandler
    {
        public override bool HandleCmdMessage(
            IEntityManager entManager,
            ICommonSession? session,
            IFullInputCmdMessage message) =>
            system.OnRemoteReleasePulledObjectInput(session, message.State);
    }

    [SubscribeLocalEvent]
    private void OnRemoteUiCheckRange(Entity<UserInterfaceComponent> entity, ref BoundUserInterfaceCheckRangeEvent args)
    {
        if (args.UiKey is RemoteControlUIKey)
            return;

        if (args.UiKey.Equals(BorgUiKey.Key)
            && IsStationAiInCore(args.Actor.Owner)
            && CanStationAiUseBorgUi(args.Actor.Owner, entity.Owner))
        {
            args.Result = BoundUserInterfaceRangeResult.Pass;
            return;
        }

        var hasRangeOverride = _remoteUiRangeOverrideActors.ContainsKey((entity.Owner, args.UiKey, args.Actor.Owner));
        var hasControlledEntity = TryGetControlledEntity(args.Actor.Owner, out var remoteEntity);

        if (hasRangeOverride
            && hasControlledEntity
            && (args.Data.InteractionRange <= 0
                || _interaction.InRangeUnobstructed(remoteEntity, entity.Owner, args.Data.InteractionRange)))
            args.Result = BoundUserInterfaceRangeResult.Pass;

        if (args.Result == BoundUserInterfaceRangeResult.Default
            && hasControlledEntity
            && _interaction.InRangeUnobstructed(remoteEntity, entity.Owner, args.Data.InteractionRange))
            args.Result = BoundUserInterfaceRangeResult.Pass;
    }

    [SubscribeLocalEvent]
    private void OnRemoteUiMessageAttempt(ref BoundUserInterfaceMessageAttempt args)
    {
        if (args.UiKey.Equals(BorgUiKey.Key)
            && HasComp<StationAiHeldComponent>(args.Actor))
        {
            if (args.Message is CloseBoundInterfaceMessage)
                return;

            if (!_playerManager.TryGetSessionByEntity(args.Actor, out _)
                || !CanStationAiUseBorgUi(args.Actor, args.Target)
                || args.Message is not OpenBoundInterfaceMessage
                    and not BorgSetNameBuiMessage
                    and not BorgToggleLockdownBuiMessage)
            {
                args.Cancel();
                return;
            }
        }

        var pendingOpenKey = (args.Actor, args.Target, args.UiKey);
        _pendingRemoteUiOpenAttempts.Remove(pendingOpenKey);

        var tracked = _remoteUiRangeOverrideActors.ContainsKey((args.Target, args.UiKey, args.Actor));
        var isController = TryGetControlledEntity(args.Actor, out var remoteEntity);

        if (isController
            && !CanRemoteControlledEntityAct(remoteEntity)
            && (tracked || args.Target == remoteEntity)
            && args.Message is not CloseBoundInterfaceMessage)
        {
            args.Cancel();
            return;
        }

        if (isController
            && tracked
            && args.UiKey is WiresUiKey
            && args.Message is WiresActionMessage wireAction)
        {
            args.Cancel();
            if (!_actionBlocker.CanInteract(remoteEntity, args.Target))
                return;
            _wires.TryDoRemoteWireAction(new Entity<WiresComponent?>(args.Target, null), remoteEntity, wireAction);
            return;
        }

        var pendingOpen = args.Message is OpenBoundInterfaceMessage
            && tracked
            && isController
            && _remoteUiInteractionRangeOverrides.ContainsKey((args.Target, args.UiKey));

        if (pendingOpen)
            _pendingRemoteUiOpenAttempts.Add(pendingOpenKey);
    }

    [SubscribeLocalEvent]
    private void OnRemoteUiAccessibleOverride(Entity<UserInterfaceComponent> entity, ref AccessibleOverrideEvent args)
    {
        if (args.Target != entity.Owner)
            return;

        if (args.Handled || args.Accessible)
            return;

        var hasOverride = false;
        var accessible = true;
        foreach (var (key, rangeOverride) in _remoteUiInteractionRangeOverrides)
        {
            if (key.UiEntity != entity.Owner)
                continue;

            var rangeActor = args.User;
            if (args.User == rangeOverride.Controller)
            {
                var uiIsOpen = _ui.IsUiOpen((entity.Owner, null), key.UiKey, args.User);
                var pendingOpen = _pendingRemoteUiOpenAttempts.Remove((args.User, entity.Owner, key.UiKey));
                if (!uiIsOpen && !pendingOpen)
                    continue;

                hasOverride = true;
                if (!TryGetControlledEntity(args.User, out rangeActor)
                    || rangeActor != rangeOverride.Remote)
                {
                    accessible = false;
                    continue;
                }
            }
            else if (rangeOverride.OriginalData.InteractionRange > 0f)
            {
                hasOverride = true;
            }
            else
            {
                continue;
            }

            if (rangeOverride.OriginalData.InteractionRange > 0f
                && (!TryComp(entity.Owner, out TransformComponent? uiXform)
                    || !TryComp(rangeActor, out TransformComponent? actorXform)
                    || uiXform.MapID != actorXform.MapID
                    || !_interaction.InRangeUnobstructed(
                        rangeActor,
                        entity.Owner,
                        rangeOverride.OriginalData.InteractionRange)))
                accessible = false;
        }

        if (!hasOverride)
            return;

        args.Handled = true;
        args.Accessible = accessible;
    }

    private bool IsRemoteUiActorInRange(EntityUid uiEntity, Enum uiKey, EntityUid actor, InterfaceData data)
    {
        if (!TryComp(uiEntity, out TransformComponent? uiXform)
            || !TryComp(actor, out TransformComponent? actorXform))
            return false;

        // Raise the content range hooks before the engine rejects actors on another map.
        var checkRange = new BoundUserInterfaceCheckRangeEvent(
            (uiEntity, uiXform),
            uiKey,
            data,
            (actor, actorXform));
        RaiseLocalEvent(uiEntity, ref checkRange, true);
        return checkRange.Result == BoundUserInterfaceRangeResult.Pass;
    }

    private void UpdateRemoteUiInteractionRanges()
    {
        foreach (var (key, rangeOverride) in _remoteUiInteractionRangeOverrides.ToArray())
        {
            if (TerminatingOrDeleted(key.UiEntity)
                || TerminatingOrDeleted(rangeOverride.Remote))
            {
                if (!TerminatingOrDeleted(key.UiEntity))
                    _ui.CloseUi((key.UiEntity, null), key.UiKey, rangeOverride.Controller);

                CleanupRemoteUiInteractionRangeOverride(key, rangeOverride);
                continue;
            }

            var actors = _ui.GetActors((key.UiEntity, null), key.UiKey).ToArray();
            if (actors.Length == 0)
            {
                CleanupRemoteUiInteractionRangeOverride(key, rangeOverride);
                continue;
            }

            if (rangeOverride.OriginalData.InteractionRange <= 0f)
                continue;

            foreach (var actor in actors)
            {
                if (IsRemoteUiActorInRange(key.UiEntity, key.UiKey, actor, rangeOverride.OriginalData))
                    continue;

                _ui.CloseUi((key.UiEntity, null), key.UiKey, actor);
            }
        }
    }

    private void CleanupRemoteUiInteractionRangeOverride(
        (EntityUid UiEntity, Enum UiKey) key,
        RemoteUiInteractionRangeOverride rangeOverride)
    {
        _pendingRemoteUiMirrors.Remove((key.UiEntity, key.UiKey, rangeOverride.Controller));
        _remoteUiMirrors.RemoveWhere(mirror =>
            mirror.UiEntity == key.UiEntity
            && mirror.UiKey.Equals(key.UiKey)
            && mirror.Controller == rangeOverride.Controller
            && mirror.Remote == rangeOverride.Remote);

        foreach (var (console, storageUi) in _remoteStorageUiActors.ToArray())
        {
            if (storageUi.Storage == key.UiEntity
                && storageUi.Controller == rangeOverride.Controller
                && storageUi.Remote == rangeOverride.Remote)
                _remoteStorageUiActors.Remove(console);
        }

        UntrackRemoteUiRangeOverrideActor(key.UiEntity, key.UiKey, rangeOverride.Controller);
        UntrackRemoteUiRangeOverrideActor(key.UiEntity, key.UiKey, rangeOverride.Remote);
    }

    private bool TryFindConsole(EntityUid remoteEntity, out Entity<RemoteControlConsoleComponent> console,
        out EntityUid controller)
    {
        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var candidateUid, out var candidate))
        {
            if (!_sharedRemoteControl.TryGetRemoteEntity((candidateUid, candidate), out var candidateRemote)
                || candidateRemote != remoteEntity
                || candidate.Controller is not { } activeController)
                continue;

            console = (candidateUid, candidate);
            controller = activeController;
            return true;
        }

        console = default;
        controller = default;
        return false;
    }

    [SubscribeLocalEvent]
    private void OnRemoteUiClosed(EntityUid uid, RemoteControlConsoleComponent component, BoundUIClosedEvent args)
    {
        if (args.UiKey.Equals(RemoteControlUIKey.Key))
            OnUiClosed(uid, component, args);
        else if (args.UiKey.Equals(RemoteControlSettingsUIKey.Key))
            OnSettingsUiClosed(uid, component, args);
    }

    private void OnUiClosed(EntityUid uid, RemoteControlConsoleComponent component, BoundUIClosedEvent args)
    {
        if (!args.Actor.Valid || _ui.IsUiOpen((uid, null), RemoteControlSettingsUIKey.Key, args.Actor))
            return;

        RemoveRemoteUser(uid, component, args.Actor);
    }

    private void OnSettingsUiClosed(EntityUid uid, RemoteControlConsoleComponent component, BoundUIClosedEvent args)
    {
        if (!args.Actor.Valid
            || _ui.IsUiOpen((uid, null), RemoteControlUIKey.Key, args.Actor)
            || (!component.EnableRemoteView
                && TryComp<ItemToggleComponent>(uid, out var toggle)
                && toggle.Activated))
            return;

        RemoveRemoteUser(uid, component, args.Actor);
    }

    private void RemoveRemoteUser(EntityUid uid, RemoteControlConsoleComponent component, EntityUid user)
    {
        if (!component.Users.Remove(user))
            return;

        if (component.Controller == user)
            SetController(uid, component, null,
                _sharedRemoteControl.TryGetRemoteEntity((uid, component), out var controlledEntity)
                    ? controlledEntity
                    : null);

        if (_sharedRemoteControl.TryGetRemoteEntity((uid, component), out var remoteEntity)
            && _playerManager.TryGetSessionByEntity(user, out var session))
        {
            RemoveRemotePvsOverrides(remoteEntity, user, session);
            _viewSubscriber.RemoveViewSubscriber(remoteEntity, session);
        }

        if (!TryComp<RelayInputMoverComponent>(user, out var relay))
            return;

        if (_sharedRemoteControl.TryGetBody((uid, component), out var body) && relay.RelayEntity == body)
            RemComp(user, relay);
    }

    private bool TryGetBorg(EntityUid brain, out EntityUid chassis)
    {
        chassis = default;
        return _container.TryGetContainingContainer(brain, out var container)
                && TryComp<BorgChassisComponent>(container.Owner, out _)
                && (chassis = container.Owner) != default;
    }

    private void DeactivateRemoteBorg(RemoteControlConsoleComponent console, EntityUid chassis)
    {
        if (!console.BorgActivatedByRemote
            || !TryComp<BorgChassisComponent>(chassis, out var chassisComp))
            return;

        _borg.SetActive((chassis, chassisComp), false);
        console.BorgActivatedByRemote = false;
    }

    private void UpdateRemoteControlledAppearance(EntityUid? remoteEntity)
    {
        if (remoteEntity is not { } remote || TerminatingOrDeleted(remote))
            return;

        var controlled = false;
        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if (console.Controller is null
                || !_sharedRemoteControl.TryGetRemoteEntity((consoleUid, console), out var controlledEntity)
                || controlledEntity != remote)
                continue;

            controlled = true;
            break;
        }

        if (controlled)
        {
            EnsureComp<StatusIconComponent>(remote);
            EnsureComp<RemoteControlActiveComponent>(remote);
        }
        else
        {
            RemComp<RemoteControlActiveComponent>(remote);
        }

        if (!TryComp<BorgChassisComponent>(remote, out var chassisComp))
            return;

        EnsureComp<AppearanceComponent>(remote);
        _appearance.SetData(remote, BorgVisualsStarlight.RemoteControlled, controlled);

        if (chassisComp.BrainContainer.ContainedEntity is { } brain)
            UpdateRemoteBrainConnectedAppearance(brain, controlled);
    }

    private void UpdateRemoteBrainConnectedAppearance(EntityUid? brain, bool connected)
    {
        if (brain is not { } remoteBrain
            || TerminatingOrDeleted(remoteBrain)
            || !HasComp<RemoteControlBrainComponent>(remoteBrain))
            return;

        EnsureComp<AppearanceComponent>(remoteBrain);
        _appearance.SetData(remoteBrain, RemoteControlBrainVisuals.Connected, connected);
    }

    private bool TryActivateRemoteBorg(RemoteControlConsoleComponent console, EntityUid chassis)
    {
        if (!TryComp<BorgChassisComponent>(chassis, out var chassisComp) || chassisComp.Active)
            return chassisComp?.Active ?? false;

        if (!_borg.TryActivate((chassis, chassisComp), allowRemoteControl: true)) return chassisComp.Active;

        console.BorgActivatedByRemote = true;
        return true;
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus != SessionStatus.Disconnected)
            return;

        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            EntityUid? disconnectedUser = null;
            foreach (var user in console.Users)
            {
                if (!_playerManager.TryGetSessionByEntity(user, out var session) || session != args.Session)
                    continue;

                if (_sharedRemoteControl.TryGetRemoteEntity((consoleUid, console), out var remoteEntity))
                {
                    if (console.Controller == user)
                        SetController(consoleUid, console, null, remoteEntity);

                    RemoveRemotePvsOverrides(remoteEntity, user, session);
                    _viewSubscriber.RemoveViewSubscriber(remoteEntity, session);
                }

                disconnectedUser = user;
                break;
            }

            if (disconnectedUser is { } userToRemove)
                console.Users.Remove(userToRemove);
        }
    }

    [SubscribeLocalEvent]
    private void OnMobStateChanged(MobStateChangedEvent args)
        => ReleaseControlIfInvalid(args.Target);

    [SubscribeLocalEvent]
    private void OnSleepStateChanged(Entity<SleepingComponent> ent, ref SleepStateChangedEvent args)
    {
        if (args.FellAsleep)
            ReleaseControlIfInvalid(ent.Owner);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var pendingMirrors = _pendingRemoteUiMirrors.ToArray();
        _pendingRemoteUiMirrors.Clear();
        foreach (var (uiEntity, uiKey, controller) in pendingMirrors)
        {
            if (!_playerManager.TryGetSessionByEntity(controller, out _))
                continue;

            if (uiKey.Equals(StorageComponent.StorageUiKey.Key))
                _storage.OpenRemoteStorageUiMirror(new Entity<StorageComponent?>(uiEntity, null), controller);
            else
                _ui.OpenUi((uiEntity, null), uiKey, controller);

            if (TryComp<UserInterfaceComponent>(uiEntity, out var uiComponent))
                Dirty(uiEntity, uiComponent);
        }

        foreach (var chassis in _pendingBorgRefreshes)
            RefreshRemoteConsoleStates(chassis);

        _pendingBorgRefreshes.Clear();

        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if (console.Controller is not { } controller
                || !_sharedRemoteControl.TryGetRemoteEntity((consoleUid, console), out var remoteEntity))
            {
                _remoteShuttlePilotStateSnapshots.Remove(consoleUid);
                continue;
            }

            // PilotComponent.Console is assigned after startup, so compare its current state each tick.
            var isPilotingShuttle = IsRemoteEntityPilotingShuttle(remoteEntity);
            if (!_remoteShuttlePilotStateSnapshots.TryGetValue(consoleUid, out var previousPilotState)
                || previousPilotState.RemoteEntity != remoteEntity
                || previousPilotState.IsPilotingShuttle != isPilotingShuttle)
                RefreshRemoteState(consoleUid, console, remoteEntity);

            if (_actionBlocker.CanConsciouslyPerformAction(controller))
                continue;

            SetController(consoleUid, console, null, remoteEntity);
        }

        UpdatePendingRemoteBorgActivations();
        UpdateRemoteUiInteractionRanges();

        // AlertsComponent is owner-only, so forward changes through active remote console UIs.
        if (_gameTiming.CurTime >= _nextRemoteAlertStateSync)
        {
            _nextRemoteAlertStateSync = _gameTiming.CurTime + _remoteAlertStateSyncInterval;
            UpdateRemoteAlertStates();
        }
    }

    private void ReleaseControlIfInvalid(EntityUid user)
    {
        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if (console.Controller != user
                || !_sharedRemoteControl.TryGetRemoteEntity((consoleUid, console), out var remoteEntity))
                continue;

            SetController(consoleUid, console, null, remoteEntity);
        }
    }

    [SubscribeLocalEvent]
    private void OnConsoleShutdown(Entity<RemoteControlConsoleComponent> entity, ref ComponentShutdown args)
    {
        _channelChangeAttempts.Remove(entity.Owner);
        _remoteAlertStateSnapshots.Remove(entity.Owner);
        _remoteShuttlePilotStateSnapshots.Remove(entity.Owner);

        if (!_sharedRemoteControl.TryGetRemoteEntity((entity.Owner, entity.Comp), out var remoteEntity))
        {
            UpdateControllerIndex(entity.Owner, entity.Comp.Controller, null);
            return;
        }

        CleanupUsers(entity, remoteEntity);
    }

    private void CleanupUsers(Entity<RemoteControlConsoleComponent> entity, EntityUid remoteEntity,
        bool clearUsers = true, bool clearController = true, bool keepToyActive = false)
    {
        var controllingUser = entity.Comp.Controller;
        if (clearController && controllingUser is { } controller)
        {
            CloseMirroredStorageUis(entity.Owner, controller);
            CloseMirroredUis(entity.Owner, controller);
            CloseRemoteBorgTypeSelectionUi(remoteEntity, controller);
        }

        DeactivateRemoteBorg(entity.Comp, remoteEntity);
        if (clearController)
        {
            UpdateControllerIndex(entity.Owner, entity.Comp.Controller, null);
            entity.Comp.Controller = null;
            if (controllingUser is not null)
                SetRemoteControlNpcState(remoteEntity, false);
            UpdateRemoteControlledAppearance(remoteEntity);
            if (controllingUser is not null)
                UpdateRemoteBrainConnectedAppearance(entity.Comp.RemoteBrain, false);
            Dirty(entity);
            _pendingRemoteBorgActivations.RemoveWhere(pending => pending.Console == entity.Owner);
            if (!keepToyActive)
                DeactivateToyRemote(entity.Owner, entity.Comp);
        }

        foreach (var user in entity.Comp.Users)
        {
            RemovePvsOverride(remoteEntity, user);

            if (user == controllingUser
                && TryComp<RelayInputMoverComponent>(user, out var relay)
                && relay.RelayEntity == remoteEntity)
            {
                if (entity.Comp.PreviousRelayEntity is { } previousRelay && Exists(previousRelay))
                    _mover.SetRelay(user, previousRelay);
                else
                    RemComp(user, relay);
            }
        }

        entity.Comp.PreviousRelayEntity = null;

        if (clearUsers)
            entity.Comp.Users.Clear();
    }

    private bool SetController(EntityUid consoleUid, RemoteControlConsoleComponent component, EntityUid? controller,
        EntityUid? remoteEntity, bool refreshUi = true, bool keepToyActive = false)
    {
        if (controller is { } controlRequester
            && remoteEntity is { } controlledEntity
            && (!CanRemoteControlTarget(consoleUid, controlledEntity, controlRequester, component)
                || !CanControlRemoteEntity(controlledEntity, component)))
        {
            if (refreshUi)
                RefreshRemoteState(consoleUid, component, controlledEntity);

            UpdateSettingsUiState(consoleUid, component);
            return false;
        }

        if (controller is { } takeoverRequester
            && remoteEntity is { } requestedRemoteEntity)
        {
            var conflictQuery = EntityQueryEnumerator<RemoteControlConsoleComponent>();
            while (conflictQuery.MoveNext(out var otherConsoleUid, out var otherConsole))
            {
                if (otherConsoleUid == consoleUid
                    || otherConsole.Controller is null
                    || !_sharedRemoteControl.TryGetRemoteEntity((otherConsoleUid, otherConsole),
                        out var otherRemoteEntity)
                    || otherRemoteEntity != requestedRemoteEntity
                    || component.RemoteControlPower > otherConsole.RemoteControlPower)
                    continue;

                PopupRemoteControlMessage(
                    Loc.GetString("remote-control-target-already-controlled"),
                    consoleUid,
                    takeoverRequester,
                    component.PreviousRelayEntity);
                if (refreshUi)
                    RefreshRemoteState(consoleUid, component, requestedRemoteEntity);

                UpdateSettingsUiState(consoleUid, component);
                return false;
            }
        }

        if (controller is { } requestedController)
        {
            var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
            while (query.MoveNext(out var otherConsoleUid, out var otherConsole))
            {
                if (otherConsoleUid == consoleUid
                    || otherConsole.Controller is not { } otherController)
                    continue;

                var controlsSameTarget = remoteEntity is { } requestedTarget
                                        && _sharedRemoteControl.TryGetRemoteEntity((otherConsoleUid, otherConsole),
                                            out var otherTarget)
                                        && otherTarget == requestedTarget;
                var controlsBySameUser = otherController == requestedController;
                if (!controlsSameTarget && !controlsBySameUser)
                    continue;

                if (controlsSameTarget && otherConsole.BorgActivatedByRemote)
                {
                    component.BorgActivatedByRemote = true;
                    otherConsole.BorgActivatedByRemote = false;
                }

                if (controlsSameTarget && !controlsBySameUser)
                    PopupRemoteControlMessage(
                        Loc.GetString("remote-control-control-taken-over"),
                        otherConsoleUid,
                        otherController,
                        otherConsole.PreviousRelayEntity);

                var otherRemoteEntity = _sharedRemoteControl.TryGetRemoteEntity((otherConsoleUid, otherConsole),
                    out var otherRemote)
                    ? otherRemote
                    : (EntityUid?)null;
                SetController(otherConsoleUid, otherConsole, null, otherRemoteEntity);
            }
        }

        if (component.Controller is { } previousController && previousController != controller)
        {
            CloseMirroredStorageUis(consoleUid, previousController);
            CloseMirroredUis(consoleUid, previousController);
        }

        if (component.Controller is { } oldController
            && _sharedRemoteControl.TryGetBody((consoleUid, component), out var oldBody)
            && TryComp<RelayInputMoverComponent>(oldController, out var oldRelay)
            && oldRelay.RelayEntity == oldBody)
        {
            if (component.PreviousRelayEntity is { } previousRelay && Exists(previousRelay))
                _mover.SetRelay(oldController, previousRelay);
            else
                RemComp(oldController, oldRelay);
        }

        component.PreviousRelayEntity = null;

        if (component.Controller is not null
            && controller is null
            && remoteEntity is { } remoteToClear
            && !TerminatingOrDeleted(remoteToClear))
            SetRemoteTypingState(remoteToClear, TypingIndicatorState.None);

        if (controller is null && component.Controller is not null && remoteEntity is { } chassis)
            DeactivateRemoteBorg(component, chassis);
        else if (controller is not null && component.Controller != controller && remoteEntity is { } chassisToActivate)
        {
            TryActivateRemoteBorg(component, chassisToActivate);
            if (TryComp<BorgChassisComponent>(chassisToActivate, out var chassisComp) && !chassisComp.Active)
                _pendingRemoteBorgActivations.Add((consoleUid, chassisToActivate));
        }

        var controllerBeforeUpdate = component.Controller;
        component.Controller = controller;
        UpdateRemoteControlledAppearance(remoteEntity);
        if (controllerBeforeUpdate is not null && controller is null)
            UpdateRemoteBrainConnectedAppearance(component.RemoteBrain, false);

        UpdateControllerIndex(consoleUid, controllerBeforeUpdate, controller);
        Dirty(consoleUid, component);

        if (remoteEntity is { } remoteNpcEntity
            && (controllerBeforeUpdate is null) != (controller is null))
            SetRemoteControlNpcState(remoteNpcEntity, controller is not null);

        if (controllerBeforeUpdate is { } disconnectedController
            && disconnectedController != controller
            && remoteEntity is { } remoteUiEntity
            && !TerminatingOrDeleted(remoteUiEntity))
            CloseRemoteBorgTypeSelectionUi(remoteUiEntity, disconnectedController);

        if (controller is null)
        {
            _pendingRemoteBorgActivations.RemoveWhere(pending => pending.Console == consoleUid);
            if (!keepToyActive)
                DeactivateToyRemote(consoleUid, component, controllerBeforeUpdate);
        }

        if (controller is { } newController
            && _sharedRemoteControl.TryGetBody((consoleUid, component), out var body)
            && IsKinematicControllerBody(body))
        {
            if (TryComp<RelayInputMoverComponent>(newController, out var existingRelay))
                component.PreviousRelayEntity = existingRelay.RelayEntity;

            _mover.SetRelay(newController, body);
        }

        if (refreshUi && remoteEntity is { } refreshEntity)
            RefreshRemoteState(consoleUid, component, refreshEntity);

        UpdateSettingsUiState(consoleUid, component);
        return true;
    }

    private void UpdateControllerIndex(EntityUid consoleUid, EntityUid? previousController, EntityUid? controller)
    {
        if (previousController is { } previous && previous != controller)
            RemoveControllerIndex(consoleUid, previous);

        if (controller is { } current)
        {
            var mapping = EnsureComp<RemoteControlControllerComponent>(current);
            mapping.Consoles.Add(consoleUid);
            Dirty(current, mapping);
        }
    }

    private void RemoveControllerIndex(EntityUid consoleUid, EntityUid controller)
    {
        if (!TryComp<RemoteControlControllerComponent>(controller, out var mapping))
            return;

        mapping.Consoles.Remove(consoleUid);
        if (mapping.Consoles.Count == 0)
            RemComp(controller, mapping);
        else
            Dirty(controller, mapping);
    }

    private void CloseMirroredStorageUis(EntityUid consoleUid, EntityUid controller)
    {
        if (!_remoteStorageUiActors.TryGetValue(consoleUid, out var storageUi)
            || storageUi.Controller != controller)
            return;

        _ui.CloseUi(storageUi.Storage, StorageComponent.StorageUiKey.Key, storageUi.Remote);
        _ui.CloseUi(storageUi.Storage, StorageComponent.StorageUiKey.Key, storageUi.Controller);
        UntrackRemoteUiRangeOverrideActor(storageUi.Storage, StorageComponent.StorageUiKey.Key, storageUi.Remote);
        UntrackRemoteUiRangeOverrideActor(storageUi.Storage, StorageComponent.StorageUiKey.Key, storageUi.Controller);
        _pendingRemoteUiMirrors.Remove((
            storageUi.Storage,
            StorageComponent.StorageUiKey.Key,
            storageUi.Controller));
        _remoteUiMirrors.Remove((
            consoleUid,
            storageUi.Storage,
            StorageComponent.StorageUiKey.Key,
            storageUi.Controller,
            storageUi.Remote));
        _remoteStorageUiActors.Remove(consoleUid);
    }

    private void CloseMirroredUis(EntityUid consoleUid, EntityUid controller)
    {
        foreach (var mirror in _remoteUiMirrors.ToArray())
        {
            if (mirror.Console != consoleUid || mirror.Controller != controller)
                continue;

            _remoteUiMirrors.Remove(mirror);
            _pendingRemoteUiMirrors.Remove((mirror.UiEntity, mirror.UiKey, mirror.Controller));
            UntrackRemoteUiRangeOverrideActor(mirror.UiEntity, mirror.UiKey, mirror.Controller);
            UntrackRemoteUiRangeOverrideActor(mirror.UiEntity, mirror.UiKey, mirror.Remote);
            _ui.CloseUi((mirror.UiEntity, null), mirror.UiKey, mirror.Controller);
            _ui.CloseUi((mirror.UiEntity, null), mirror.UiKey, mirror.Remote);
        }
    }

    private void CloseRemoteBorgTypeSelectionUi(EntityUid remoteEntity, EntityUid controller)
    {
        var uiKey = BorgSwitchableTypeUiKey.SelectBorgType;
        _pendingRemoteUiMirrors.Remove((remoteEntity, uiKey, controller));
        _remoteUiMirrors.RemoveWhere(mirror =>
            mirror.UiEntity == remoteEntity && mirror.UiKey.Equals(uiKey) && mirror.Controller == controller);
        _ui.CloseUi((remoteEntity, null), uiKey, controller);
        UntrackRemoteUiRangeOverrideActor(remoteEntity, uiKey, controller);
    }

    private bool IsKinematicControllerBody(EntityUid entity)
        => TryComp<PhysicsComponent>(entity, out var physics)
            && physics.BodyType == BodyType.KinematicController;

    private bool RequiresStationAi(RemoteControlConsoleComponent console)
        => TryComp<RemoteControlBrainComponent>(console.RemoteBrain, out var brain) && brain.StationAiOnly;

    private bool CanControlRemoteEntity(EntityUid remoteEntity, RemoteControlConsoleComponent console)
        => IsKinematicControllerBody(remoteEntity)
            || (console.RemoteBrain == remoteEntity && RequiresStationAi(console));

    private bool CanRemoteControlTarget(
        EntityUid consoleUid,
        EntityUid remoteEntity,
        EntityUid controller,
        RemoteControlConsoleComponent console)
    {
        if (RequiresStationAi(console)
            && (!HasComp<StationAiHeldComponent>(controller)
                || !_playerManager.TryGetSessionByEntity(controller, out _)))
        {
            PopupRemoteControlMessage(
                Loc.GetString("remote-control-target-station-ai-only"),
                consoleUid,
                controller,
                console.PreviousRelayEntity);
            return false;
        }

        if (!HasComp<ActorComponent>(remoteEntity)
            || console.RemoteControlPower > PlayerPossessionRemoteControlPower)
            return true;

        PopupRemoteControlMessage(
            Loc.GetString("remote-control-target-player-controlled"),
            consoleUid,
            controller,
            console.PreviousRelayEntity);
        return false;
    }

    private void PopupRemoteControlMessage(
        string message,
        EntityUid fallbackEntity,
        EntityUid recipient,
        EntityUid? previousRelayEntity = null)
    {
        var popupEntity = fallbackEntity;
        if (previousRelayEntity is { } previous && !TerminatingOrDeleted(previous))
        {
            popupEntity = previous;
        }
        else if (TryComp<RelayInputMoverComponent>(recipient, out var relay)
            && !TerminatingOrDeleted(relay.RelayEntity))
        {
            popupEntity = relay.RelayEntity;
        }

        _popup.PopupEntity(message, popupEntity, recipient);
    }

    private void DeactivateToyRemote(EntityUid consoleUid, RemoteControlConsoleComponent component, EntityUid? user = null)
    {
        if (component.EnableRemoteView
            || !TryComp<ItemToggleComponent>(consoleUid, out var toggle)
            || !toggle.Activated)
            return;

        _itemToggle.TryDeactivate((consoleUid, toggle), user, predicted: false, showPopup: false);
    }

    private void RefreshRemoteState(EntityUid consoleUid, RemoteControlConsoleComponent component,
        EntityUid remoteEntity)
    {
        foreach (var user in component.Users)
            if (_playerManager.TryGetSessionByEntity(user, out var session))
                AddRemotePvsOverrides(remoteEntity, user, session);

        var actionEntities = component.EnableRemoteView
            ? GetRemoteActionEntities(remoteEntity)
            : new HashSet<EntityUid>();
        var quickConstructionItem = component.EnableRemoteView ? GetRemoteQuickConstructionItem(remoteEntity) : null;
        var alerts = UpdateRemoteAlertStateSnapshot(consoleUid, component, remoteEntity);
        var remoteEntityIsPilotingShuttle = IsRemoteEntityPilotingShuttle(remoteEntity);
        if (component.Controller is not null)
            _remoteShuttlePilotStateSnapshots[consoleUid] = (remoteEntity, remoteEntityIsPilotingShuttle);
        else
            _remoteShuttlePilotStateSnapshots.Remove(consoleUid);

        _ui.SetUiState(consoleUid, RemoteControlUIKey.Key,
            new RemoteControlConsoleBuiState
            {
                Connected = true,
                EnableRemoteView = component.EnableRemoteView,
                RemoteEntity = GetNetEntity(remoteEntity),
                RemoteEntityIsPilotingShuttle = remoteEntityIsPilotingShuttle,
                Controller = component.Controller is { } controllerUser ? GetNetEntity(controllerUser) : null,
                Actions = GetRemoteActions(actionEntities),
                QuickConstructionItem = quickConstructionItem is { } item ? GetNetEntity(item) : null,
                Hands =
                    component.EnableRemoteView
                        ? GetRemoteHands(remoteEntity)
                        : Array.Empty<RemoteControlHandState>(),
                Inventory =
                    component.EnableRemoteView
                        ? GetRemoteInventory(remoteEntity)
                        : Array.Empty<RemoteControlInventorySlotState>(),
                SelectedAction = component.EnableRemoteView ? GetSelectedRemoteAction(remoteEntity) : null,
                Alerts = alerts
            });
    }

    private bool IsRemoteEntityPilotingShuttle(EntityUid remoteEntity)
        => TryComp<PilotComponent>(remoteEntity, out var pilot) && pilot.Console is not null;

    private void UpdateRemoteAlertStates()
    {
        var activeConsoles = new HashSet<EntityUid>();
        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if (!console.EnableRemoteView
                || console.Users.Count == 0
                || !_sharedRemoteControl.TryGetRemoteEntity((consoleUid, console), out var remoteEntity)
                || TerminatingOrDeleted(remoteEntity))
                continue;

            activeConsoles.Add(consoleUid);
            var alerts = GetRemoteAlertStates(remoteEntity);
            if (_remoteAlertStateSnapshots.TryGetValue(consoleUid, out var snapshot)
                && snapshot.RemoteEntity == remoteEntity
                && AlertStatesEqual(snapshot.Alerts, alerts))
                continue;

            RefreshRemoteState(consoleUid, console, remoteEntity);
        }

        foreach (var consoleUid in _remoteAlertStateSnapshots.Keys.Where(uid => !activeConsoles.Contains(uid)).ToArray())
            _remoteAlertStateSnapshots.Remove(consoleUid);
    }

    private Dictionary<AlertKey, AlertState> UpdateRemoteAlertStateSnapshot(
        EntityUid consoleUid,
        RemoteControlConsoleComponent component,
        EntityUid remoteEntity)
    {
        if (!component.EnableRemoteView)
        {
            _remoteAlertStateSnapshots.Remove(consoleUid);
            return new();
        }

        var alerts = GetRemoteAlertStates(remoteEntity);
        _remoteAlertStateSnapshots[consoleUid] = (remoteEntity, alerts);
        return alerts;
    }

    private Dictionary<AlertKey, AlertState> GetRemoteAlertStates(EntityUid remoteEntity)
        => TryComp<AlertsComponent>(remoteEntity, out var alerts)
            ? new Dictionary<AlertKey, AlertState>(alerts.Alerts)
            : new Dictionary<AlertKey, AlertState>();

    private static bool AlertStatesEqual(
        IReadOnlyDictionary<AlertKey, AlertState> first,
        IReadOnlyDictionary<AlertKey, AlertState> second)
    {
        if (first.Count != second.Count)
            return false;

        foreach (var (key, state) in first)
            if (!second.TryGetValue(key, out var other) || state != other)
                return false;

        return true;
    }

    private EntityUid? GetRemoteQuickConstructionItem(EntityUid remoteEntity)
    {
        if (!TryComp<HandsComponent>(remoteEntity, out var hands))
            return null;

        var activeItem = _hands.GetActiveItem((remoteEntity, hands));
        return activeItem is { } active
            && HasComp<QuickConstructableComponent>(active)
            && _ui.IsUiOpen(active, QuickConstructionUiKey.Key, remoteEntity)
            ? active
            : null;
    }

    private NetEntity? GetSelectedRemoteAction(EntityUid remoteEntity)
    {
        if (!TryComp<BorgChassisComponent>(remoteEntity, out var chassis)
            || chassis.SelectedModule is not { } module
            || !TryComp<SelectableBorgModuleComponent>(module, out var selectable)
            || selectable.ModuleSwapActionEntity is not { } action)
            return null;

        return GetNetEntity(action);
    }

    private RemoteControlHandState[] GetRemoteHands(EntityUid remoteEntity)
    {
        if (!TryComp<HandsComponent>(remoteEntity, out var hands))
            return Array.Empty<RemoteControlHandState>();

        var result = new List<RemoteControlHandState>(hands.SortedHands.Count);
        foreach (var hand in hands.SortedHands)
        {
            _hands.TryGetHeldItem((remoteEntity, hands), hand, out var item);
            result.Add(new RemoteControlHandState
            {
                Name = hand,
                Location = hands.Hands[hand].Location,
                EmptyRepresentative = hands.Hands[hand].EmptyRepresentative,
                HeldItem = item is { } held ? GetNetEntity(held) : null,
                Active = hands.ActiveHandId == hand
            });
        }

        return result.ToArray();
    }

    private RemoteControlInventorySlotState[] GetRemoteInventory(EntityUid remoteEntity)
    {
        if (!TryComp<InventoryComponent>(remoteEntity, out var inventory))
            return Array.Empty<RemoteControlInventorySlotState>();

        var result = new List<RemoteControlInventorySlotState>(inventory.Slots.Length);
        foreach (var slot in inventory.Slots)
        {
            _inventory.TryGetSlotEntity(remoteEntity, slot.Name, out var item, inventory);
            result.Add(new RemoteControlInventorySlotState
            {
                Name = slot.Name,
                Group = slot.SlotGroup,
                TextureName = "Slots/" + slot.TextureName,
                FullTextureName = slot.FullTextureName,
                ButtonOffset = slot.UIWindowPosition,
                Item = item is { } equipped ? GetNetEntity(equipped) : null,
                HasStorage = item is { } storageItem && HasComp<StorageComponent>(storageItem)
            });
        }

        return result.ToArray();
    }

    private NetEntity[] GetRemoteActions(HashSet<EntityUid> actionEntities)
    {
        var result = new NetEntity[actionEntities.Count];
        var index = 0;
        foreach (var action in actionEntities.OrderBy(action => action.Id))
            result[index++] = GetNetEntity(action);

        return result;
    }

    private void AddRemotePvsOverrides(EntityUid remoteEntity, EntityUid user, ICommonSession session)
    {
        _pvsOverride.AddSessionOverride(remoteEntity, session);

        if (_remoteActionOverrides.TryGetValue(user, out var previousActions))
        {
            foreach (var action in previousActions)
                _pvsOverride.RemoveSessionOverride(action, session);

            previousActions.Clear();
        }

        if (!_remoteActionOverrides.TryGetValue(user, out var actionOverrides))
        {
            actionOverrides = new HashSet<EntityUid>();
            _remoteActionOverrides[user] = actionOverrides;
        }

        if (TryComp<BorgChassisComponent>(remoteEntity, out var chassis))
            foreach (var module in chassis.ModuleContainer.ContainedEntities)
            {
                _pvsOverride.AddSessionOverride(module, session);
                actionOverrides.Add(module);
            }

        if (TryComp<HandsComponent>(remoteEntity, out var hands))
            foreach (var hand in hands.SortedHands)
            {
                if (!_hands.TryGetHeldItem((remoteEntity, hands), hand, out var held))
                    continue;

                _pvsOverride.AddSessionOverride(held.Value, session);
                actionOverrides.Add(held.Value);
            }

        foreach (var action in GetRemoteActionEntities(remoteEntity))
        {
            _pvsOverride.AddSessionOverride(action, session);
            actionOverrides.Add(action);
        }
    }

    private void RemoveRemotePvsOverrides(EntityUid remoteEntity, EntityUid user, ICommonSession session)
    {
        _pvsOverride.RemoveSessionOverride(remoteEntity, session);

        if (_remoteActionOverrides.Remove(user, out var actionOverrides))
            foreach (var action in actionOverrides)
                _pvsOverride.RemoveSessionOverride(action, session);
    }

    private void RemovePvsOverride(EntityUid remoteEntity, EntityUid user)
    {
        if (_playerManager.TryGetSessionByEntity(user, out var session))
        {
            RemoveRemotePvsOverrides(remoteEntity, user, session);
            _viewSubscriber.RemoveViewSubscriber(remoteEntity, session);
        }
    }

    #region Chat

    private void OnRemoteControllerTypingChanged(TypingChangedEvent ev, EntitySessionEventArgs args)
    {
        var controller = args.SenderSession.AttachedEntity;
        if (controller is not { } controllerEntity)
            return;

        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if (!console.EnableRemoteView
                || console.Controller != controllerEntity
                || !_sharedRemoteControl.TryGetRemoteEntity((consoleUid, console), out var remoteEntity)
                || TerminatingOrDeleted(remoteEntity))
                continue;

            SetRemoteTypingState(remoteEntity, ev.State);
        }
    }

    private void SetRemoteTypingState(EntityUid remoteEntity, TypingIndicatorState state)
    {
        EnsureComp<AppearanceComponent>(remoteEntity);
        EnsureComp<TypingIndicatorComponent>(remoteEntity);
        _appearance.SetData(remoteEntity, TypingIndicatorVisuals.State, state);
    }

    [SubscribeLocalEvent]
    private void OnRemoteControllerSpoke(EntitySpokeEvent ev)
    {
        if (TerminatingOrDeleted(ev.Source)
            || !TryComp<RemoteControlControllerComponent>(ev.Source, out var controller))
            return;

        var spokenAt = new HashSet<EntityUid>();
        foreach (var consoleUid in controller.Consoles)
        {
            if (!TryComp<RemoteControlConsoleComponent>(consoleUid, out var console)
                || !console.EnableRemoteView
                || console.Controller != ev.Source
                || !_sharedRemoteControl.TryGetRemoteEntity((consoleUid, console), out var remoteEntity)
                || remoteEntity == ev.Source
                || TerminatingOrDeleted(remoteEntity)
                || !spokenAt.Add(remoteEntity))
                continue;

            _tts.PlaySpeechAt(remoteEntity, ev);
        }
    }

    [SubscribeLocalEvent]
    private void OnExpandRemoteControlChatRecipients(ExpandICChatRecipientsEvent ev)
    {
        if (TerminatingOrDeleted(ev.Source))
            return;

        var sourceXform = Transform(ev.Source);

        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if (!console.EnableRemoteView
                || !_sharedRemoteControl.TryGetRemoteEntity((consoleUid, console), out var remoteEntity)
                || TerminatingOrDeleted(remoteEntity))
                continue;

            var remoteXform = Transform(remoteEntity);
            if (console.Controller is { } controller
                && _playerManager.TryGetSessionByEntity(controller, out var controllerSession)
                && sourceXform.MapID == remoteXform.MapID
                && sourceXform.Coordinates.TryDistance(EntityManager, remoteXform.Coordinates, out var controllerDistance)
                && WithinListenerRange(remoteEntity, ev.VoiceRange, controllerDistance, ev.IsWhisper))
            {
                bool? hideChatOverride = ev.Source == remoteEntity ? false : null;
                var remoteRecipient = new ICChatRecipientData(
                    controllerDistance,
                    false,
                    HideChatOverride: hideChatOverride,
                    RemoteListener: remoteEntity);

                if (ev.Source == remoteEntity)
                    ev.Recipients[controllerSession] = remoteRecipient;
                else
                    ev.Recipients.TryAdd(controllerSession, remoteRecipient);
            }

            if (console.Controller != ev.Source)
                continue;

            foreach (var session in _playerManager.Sessions)
            {
                if (session.AttachedEntity is not { Valid: true } listener
                    || listener == remoteEntity
                    || ev.Recipients.ContainsKey(session))
                    continue;

                var listenerXform = Transform(listener);
                if (listenerXform.MapID != remoteXform.MapID
                    || !remoteXform.Coordinates.TryDistance(EntityManager, listenerXform.Coordinates, out var distance)
                    || !WithinListenerRange(listener, ev.VoiceRange, distance, ev.IsWhisper))
                    continue;

                ev.Recipients.Add(session, new ICChatRecipientData(distance, false, RemoteSource: remoteEntity));
            }
        }
    }

    private bool WithinListenerRange(EntityUid listener, float baseRange, float distance, bool isWhisper)
    {
        if (!TryComp<ChatListenerRangeComponent>(listener, out var range)
            || !range.AllowExtendListenRange)
            return distance < baseRange;

        var extendedRange = isWhisper ? range.WhisperMuffledRange : range.VoiceRange;
        return distance < Math.Max(baseRange, extendedRange);
    }

    #endregion
}
