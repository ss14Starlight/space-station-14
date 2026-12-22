using Content.Server.Power.EntitySystems;
using Content.Server.Salvage.Expeditions;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Events;
using Content.Server.Station.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.Alert;
using Content.Shared.Popups;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.Events;
using Content.Shared.Shuttles.Systems;
using Content.Shared.Tag;
using Content.Shared.Movement.Systems;
using Content.Shared.Power;
using Content.Shared.Shuttles.UI.MapObjects;
using Content.Shared.Timing;
using Robust.Server.GameObjects;
using Robust.Shared.Collections;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Utility;
using Content.Shared.UserInterface;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Content.Server._Starlight.Shuttles.Systems;
using Content.Server._Starlight.Shuttles.Components;
using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared._Starlight.Shuttles.Events;
using Content.Shared.Medical.CrewMonitoring;
using Content.Shared._Starlight.Medical.CrewMonitoring; //Starlight
using Content.Shared.Silicons.StationAi;
using Content.Server.Silicons.StationAi;

namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleConsoleSystem : SharedShuttleConsoleSystem
{
    [Dependency] private SharedMapSystem _mapSystem = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private AlertsSystem _alertsSystem = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private TagSystem _tags = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private SharedContentEyeSystem _eyeSystem = default!;
    [Dependency] private ILogManager _log = default!;
    [Dependency] private RadarLaserSystem _laserSystem = default!; // _Starlight
    [Dependency] private IGameTiming _timing = default!; // _Starlight
    [Dependency] private StationAiSystem _stationAiSystem = default!; // Starlight

    #region Starlight
    // Periodic blip/laser update
    // How often (in seconds) to push fresh blip state to all open radar consoles.
    private const float BlipUpdateInterval = 0.25f;
    private float _blipUpdateTimer;

    /// <summary>
    /// How often to transmit UI updates when a player is actively looking at a console.
    /// </summary>
    private static readonly TimeSpan _activeUpdateInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// How often to transmit UI updates when nobody is actively looking at a console. This makes it so that the
    /// consoles show a slightly outdated state initially when opened, rather than just a blank screen.
    /// </summary>
    private static readonly TimeSpan _idleUpdateInterval = TimeSpan.FromSeconds(10);

    // FTL setup raises UndockEvent before the shuttle's FTLComponent is initialized.
    private bool _refreshAfterUndock;
    #endregion

    private EntityQuery<MetaDataComponent> _metaQuery;
    private EntityQuery<TransformComponent> _xformQuery;

    private readonly HashSet<Entity<ShuttleConsoleComponent>> _consoles = new();
    private ISawmill _sawmill = default!;

    private static readonly ProtoId<TagPrototype> CanPilotTag = "CanPilot";

    public override void Initialize()
    {
        _sawmill = _log.GetSawmill("ftl");
        base.Initialize();

        _metaQuery = GetEntityQuery<MetaDataComponent>();
        _xformQuery = GetEntityQuery<TransformComponent>();

        SubscribeLocalEvent<ShuttleConsoleComponent, ComponentShutdown>(OnConsoleShutdown);
        SubscribeLocalEvent<ShuttleConsoleComponent, PowerChangedEvent>(OnConsolePowerChange);
        SubscribeLocalEvent<ShuttleConsoleComponent, AnchorStateChangedEvent>(OnConsoleAnchorChange);
        SubscribeLocalEvent<ShuttleConsoleComponent, AfterActivatableUIOpenEvent>(OnConsoleUIOpenAttempt);
        Subs.BuiEvents<ShuttleConsoleComponent>(ShuttleConsoleUiKey.Key, subs =>
        {
            subs.Event<ShuttleConsoleFTLBeaconMessage>(OnBeaconFTLMessage);
            subs.Event<ShuttleConsoleFTLPositionMessage>(OnPositionFTLMessage);
            subs.Event<ShuttleConsoleSectorMapDestinationMessage>(OnSectorMapDestinationMessage); // Starlight
            subs.Event<ShuttleConsoleSectorMapPointMessage>(OnSectorMapPointMessage); // Starlight
            subs.Event<ShuttleConsoleSectorMapAbortMessage>(OnSectorMapAbortMessage); // Starlight
            subs.Event<CrewMonitoringWarpRequestMessage>((uid, component, args) => HandleWarpRequest(args)); // Starlight
            subs.Event<BoundUIClosedEvent>(OnConsoleUIClose);
        });

        SubscribeLocalEvent<DroneConsoleComponent, ConsoleShuttleEvent>(OnCargoGetConsole);
        SubscribeLocalEvent<DroneConsoleComponent, AfterActivatableUIOpenEvent>(OnDronePilotConsoleOpen);
        Subs.BuiEvents<DroneConsoleComponent>(ShuttleConsoleUiKey.Key, subs =>
        {
            subs.Event<CrewMonitoringWarpRequestMessage>((uid, component, args) => HandleWarpRequest(args)); // Starlight
            subs.Event<BoundUIClosedEvent>(OnDronePilotConsoleClose);
        });

        SubscribeLocalEvent<DockEvent>(OnDock);
        SubscribeLocalEvent<UndockEvent>(OnUndock);

        SubscribeLocalEvent<PilotComponent, ComponentGetState>(OnGetState);
        SubscribeLocalEvent<PilotComponent, StopPilotingAlertEvent>(OnStopPilotingAlert);

        SubscribeLocalEvent<FTLDestinationComponent, ComponentStartup>(OnFtlDestStartup);
        SubscribeLocalEvent<FTLDestinationComponent, ComponentShutdown>(OnFtlDestShutdown);

        InitializeFTL();
    }

    private void OnFtlDestStartup(EntityUid uid, FTLDestinationComponent component, ComponentStartup args)
    {
        RefreshShuttleConsoles();
    }

    private void OnFtlDestShutdown(EntityUid uid, FTLDestinationComponent component, ComponentShutdown args)
    {
        RefreshShuttleConsoles();
    }

    private void OnDock(DockEvent ev)
    {
        RefreshShuttleConsoles();
    }

    private void OnUndock(UndockEvent ev)
    {
        // Starlight - start
        _refreshAfterUndock = true;
        // Starlight - end
    }

    /// <summary>
    /// Refreshes all the shuttle console data for a particular grid.
    /// </summary>
    public void RefreshShuttleConsoles(EntityUid gridUid)
    {
        var exclusions = new List<ShuttleExclusionObject>();
        GetExclusions(ref exclusions);
        _consoles.Clear();
        _lookup.GetChildEntities(gridUid, _consoles);
        DockingInterfaceState? dockState = null;
        DockingPortStates? dockingPortStates = null; // Starlight

        foreach (var entity in _consoles)
        {
            UpdateState(entity, ref dockState, ref dockingPortStates); // Starlight: +dockingPortStates
        }
    }

    /// <summary>
    /// Refreshes all of the data for shuttle consoles.
    /// </summary>
    public void RefreshShuttleConsoles(bool forceUpdate = true)
    {
        var exclusions = new List<ShuttleExclusionObject>();
        GetExclusions(ref exclusions);
        var query = AllEntityQuery<ShuttleConsoleComponent>();
        DockingInterfaceState? dockState = null;
        DockingPortStates? dockingPortStates = null; // Starlight

        while (query.MoveNext(out var uid, out _))
        {
            UpdateState(uid, ref dockState, ref dockingPortStates, forceUpdate); // Starlight: +dockingPortStates
        }
    }

    /// <summary>
    /// Stop piloting if the window is closed.
    /// </summary>
    private void OnConsoleUIClose(EntityUid uid, ShuttleConsoleComponent component, BoundUIClosedEvent args)
    {
        if ((ShuttleConsoleUiKey)args.UiKey != ShuttleConsoleUiKey.Key)
        {
            return;
        }

        RemovePilot(args.Actor);
    }

    private void OnConsoleUIOpenAttempt(EntityUid uid, ShuttleConsoleComponent component,
        AfterActivatableUIOpenEvent args)
    {
        TryPilot(args.User, uid);
    }

    #region Starlight
    private void HandleWarpRequest(CrewMonitoringWarpRequestMessage args)
    {
        if (args.Actor is not { Valid: true } actor || !HasComp<StationAiHeldComponent>(actor))
            return;

        EntityCoordinates coordinates;
        try
        {
            coordinates = GetCoordinates(args.Coordinates);
        }
        catch
        {
            return;
        }

        _stationAiSystem.TryWarpEyeToCoordinates((actor, null), coordinates);
    }
    #endregion

    private void OnConsoleAnchorChange(EntityUid uid, ShuttleConsoleComponent component,
        ref AnchorStateChangedEvent args)
    {
        DockingInterfaceState? dockState = null;
        DockingPortStates? dockingPortStates = null; // Starlight
        UpdateState(uid, ref dockState, ref dockingPortStates); // Starlight
    }

    private void OnConsolePowerChange(EntityUid uid, ShuttleConsoleComponent component, ref PowerChangedEvent args)
    {
        DockingInterfaceState? dockState = null;
        DockingPortStates? dockingPortStates = null; // Starlight
        UpdateState(uid, ref dockState, ref dockingPortStates); // Starlight
        RefreshDroneConsoles(); // Starlight
    }

    private bool TryPilot(EntityUid user, EntityUid uid)
    {
        var canUseConsole = _blocker.CanInteract(user, uid) || IsSlottedPAI(user, uid); // Starlight-edit: PAI's can be slotted into consoles, including shuttle consoles.

        if (!_tags.HasTag(user, CanPilotTag) ||
            !TryComp<ShuttleConsoleComponent>(uid, out var component) ||
            !this.IsPowered(uid, EntityManager) ||
            !Transform(uid).Anchored ||
            !canUseConsole)
        {
            return false;
        }

        var pilotComponent = EnsureComp<PilotComponent>(user);
        var console = pilotComponent.Console;

        if (console != null)
        {
            RemovePilot(user, pilotComponent);

            // This feels backwards; is this intended to be a toggle?
            if (console == uid)
                return false;
        }

        AddPilot(uid, user, component);
        return true;
    }

    private void OnGetState(EntityUid uid, PilotComponent component, ref ComponentGetState args)
    {
        args.State = new PilotComponentState(GetNetEntity(component.Console));
    }

    private void OnStopPilotingAlert(Entity<PilotComponent> ent, ref StopPilotingAlertEvent args)
    {
        if (ent.Comp.Console != null)
        {
            RemovePilot(ent, ent);
        }
    }

    /// <summary>
    /// Returns the position and angle of all dockingcomponents.
    /// </summary>
    public Dictionary<NetEntity, List<DockingPortState>> GetAllDocks()
    {
        // TODO: NEED TO MAKE SURE THIS UPDATES ON ANCHORING CHANGES!
        var result = new Dictionary<NetEntity, List<DockingPortState>>();
        var query = AllEntityQuery<DockingComponent, TransformComponent, MetaDataComponent>();

        while (query.MoveNext(out var uid, out var comp, out var xform, out var metadata))
        {
            if (xform.ParentUid != xform.GridUid)
                continue;

            var gridDocks = result.GetOrNew(GetNetEntity(xform.GridUid.Value));

            var state = new DockingPortState()
            {
                Name = metadata.EntityName,
                Coordinates = GetNetCoordinates(xform.Coordinates),
                Angle = xform.LocalRotation,
                Entity = GetNetEntity(uid),
                GridDockedWith =
                    _xformQuery.TryGetComponent(comp.DockedWith, out var otherDockXform) ?
                    GetNetEntity(otherDockXform.GridUid) :
                    null,
                Color = comp.RadarColor,
                HighlightedColor = comp.HighlightedRadarColor
            };

            gridDocks.Add(state);
        }

        return result;
    }

    private void UpdateState(EntityUid consoleUid, ref DockingInterfaceState? dockState, ref DockingPortStates? dockingPortStates, bool forceUpdate = true) // Starlight: +DockingPortStates, forceUpdate
    {
        EntityUid? entity = consoleUid;

        // Starlight BEGIN
        if (!TryComp<ShuttleConsoleComponent>(consoleUid, out var component)) return;
        var shouldIdleUpdate = component.LastInterfaceUpdateTime + _idleUpdateInterval < _timing.CurTime;
        var shouldActiveUpdate = component.LastInterfaceUpdateTime + _activeUpdateInterval < _timing.CurTime &&
                                 _ui.IsUiOpen(consoleUid, ShuttleConsoleUiKey.Key);
        if (!_ui.HasUi(consoleUid, ShuttleConsoleUiKey.Key) || !(forceUpdate || shouldIdleUpdate || shouldActiveUpdate))
            return;
        component.LastInterfaceUpdateTime = _timing.CurTime;
        // Starlight END

        var getShuttleEv = new ConsoleShuttleEvent
        {
            Console = entity,
        };

        RaiseLocalEvent(entity.Value, ref getShuttleEv);
        entity = getShuttleEv.Console;

        TryComp(entity, out TransformComponent? consoleXform);
        var shuttleGridUid = consoleXform?.GridUid;

        NavInterfaceState navState;
        ShuttleMapInterfaceState mapState;
        var surfaceMode = false; // Starlight
        NetEntity? surfaceMapGrid = null; // Starlight
        dockState ??= GetDockState();
        dockingPortStates ??= GetDockingPortStates(); // Starlight

        if (shuttleGridUid != null && entity != null)
        {
            navState = GetNavState(entity.Value); // Starlight: -dockState.Docks
            mapState = GetMapState(shuttleGridUid.Value);
            PopulateSectorMapState(consoleUid, shuttleGridUid.Value, mapState); // Starlight
            // Starlight - start
            if (consoleXform?.MapUid is { } mapUid && TryComp<SalvageExpeditionComponent>(mapUid, out _))
            {
                surfaceMode = true;
                surfaceMapGrid = GetNetEntity(mapUid);
            }
            // Starlight - end
        }
        else
        {
            navState = new NavInterfaceState(0f, null, null); // Starlight: -dict
            mapState = new ShuttleMapInterfaceState(
                FTLState.Invalid,
                default,
                new List<ShuttleBeaconObject>(),
                new List<ShuttleExclusionObject>());
        }

        if (_ui.HasUi(consoleUid, ShuttleConsoleUiKey.Key))
        {
            // _Starlight - populate blips and laser traces
            // Populate radar blips for entities with RadarBlipComponent (e.g. artillery shells)
            var consoleMapCoords = _transform.GetMapCoordinates(consoleUid);
            var maxRangeSq = navState.MaxRange * navState.MaxRange;
            var blipQuery = AllEntityQuery<RadarBlipComponent, TransformComponent>();
            while (blipQuery.MoveNext(out var blipUid, out var blip, out var blipXform))
            {
                if (blip.RequireInSpace && blipXform.GridUid != null)
                    continue;
                if (blipXform.MapID != consoleMapCoords.MapId)
                    continue;
                var blipMapCoords = _transform.GetMapCoordinates(blipUid, blipXform);
                if ((blipMapCoords.Position - consoleMapCoords.Position).LengthSquared() > maxRangeSq)
                    continue;
                navState.Blips.Add(new RadarBlipData(GetNetCoordinates(blipXform.Coordinates), blip.Color, blip.Scale, blip.Shape)); // _Starlight - shape
            }

            // _Starlight - Apollo hitscan laser beam traces
            // Populate laser traces from hitscan guns with RadarLaserTrackerComponent.
            var laserQuery = AllEntityQuery<RadarLaserTrackerComponent, TransformComponent>();
            while (laserQuery.MoveNext(out var laserUid, out var tracker, out var laserXform))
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

            _ui.SetUiState(consoleUid, ShuttleConsoleUiKey.Key, new ShuttleBoundUserInterfaceState(navState, mapState, dockState, dockingPortStates, surfaceMode, surfaceMapGrid)); // Starlight: +dockingPortStates +surfaceMode +surfaceMapGrid
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Starlight - start
        if (_refreshAfterUndock)
        {
            _refreshAfterUndock = false;
            RefreshShuttleConsoles();
        }
        // Starlight - end

        var toRemove = new ValueList<(EntityUid, PilotComponent)>();
        var query = EntityQueryEnumerator<PilotComponent>();

        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Console == null)
                continue;

            var canUseConsole = _blocker.CanInteract(uid, comp.Console.Value) || IsSlottedPAI(uid, comp.Console.Value); // Starlight-edit: PAI's can be slotted into consoles, including shuttle consoles.

            if (!canUseConsole)
            {
                // Starlight - start
                if (ShouldPreservePilotDuringFTLOrDocking(uid, comp))
                    continue;
                // Starlight - end

                toRemove.Add((uid, comp));
            }
        }

        foreach (var (uid, comp) in toRemove)
        {
            RemovePilot(uid, comp);
        }

        // Starlight - Start
        _blipUpdateTimer += frameTime;
        if (_blipUpdateTimer >= BlipUpdateInterval)
        {
            _blipUpdateTimer = 0;
            // _Starlight - prune expired Apollo laser traces before syncing state
            _laserSystem.PruneExpiredTraces((float)_timing.CurTime.TotalSeconds);
        }

        RefreshShuttleConsoles(false); // Starlight
    }

    protected override void HandlePilotShutdown(EntityUid uid, PilotComponent component, ComponentShutdown args)
    {
        base.HandlePilotShutdown(uid, component, args);
        RemovePilot(uid, component);
    }

    private void OnConsoleShutdown(EntityUid uid, ShuttleConsoleComponent component, ComponentShutdown args)
    {
        ClearPilots(component);
        // Starlight - start
        RemoveRemoteGridAccess(uid);
        RefreshDroneConsoles();
        // Starlight - end
    }

    public void AddPilot(EntityUid uid, EntityUid entity, ShuttleConsoleComponent component)
    {
        if (!TryComp(entity, out PilotComponent? pilotComponent)
        || component.SubscribedPilots.Contains(entity))
        {
            return;
        }

        _eyeSystem.SetZoom(entity, component.Zoom, ignoreLimits: true);

        component.SubscribedPilots.Add(entity);

        _alertsSystem.ShowAlert(entity, pilotComponent.PilotingAlert);

        pilotComponent.Console = uid;
        ActionBlockerSystem.UpdateCanMove(entity);
        pilotComponent.Position = Comp<TransformComponent>(entity).Coordinates;
        Dirty(entity, pilotComponent);
    }

    public void RemovePilot(EntityUid pilotUid, PilotComponent pilotComponent)
    {
        var console = pilotComponent.Console;

        if (!TryComp<ShuttleConsoleComponent>(console, out var helm))
            return;

        pilotComponent.Console = null;
        pilotComponent.Position = null;
        _eyeSystem.ResetZoom(pilotUid);

        if (!helm.SubscribedPilots.Remove(pilotUid))
            return;

        _alertsSystem.ClearAlert(pilotUid, pilotComponent.PilotingAlert);

        _popup.PopupEntity(Loc.GetString("shuttle-pilot-end"), pilotUid, pilotUid);

        if (pilotComponent.LifeStage < ComponentLifeStage.Stopping)
            RemComp<PilotComponent>(pilotUid);
    }

    public void RemovePilot(EntityUid entity)
    {
        if (!TryComp(entity, out PilotComponent? pilotComponent))
            return;

        RemovePilot(entity, pilotComponent);
    }

    public void ClearPilots(ShuttleConsoleComponent component)
    {
        var query = GetEntityQuery<PilotComponent>();
        while (component.SubscribedPilots.TryGetValue(0, out var pilot))
        {
            if (query.TryGetComponent(pilot, out var pilotComponent))
                RemovePilot(pilot, pilotComponent);
        }
    }

    /// <summary>
    /// Specific for a particular shuttle.
    /// </summary>
    public NavInterfaceState GetNavState(Entity<RadarConsoleComponent?, TransformComponent?> entity) // Starlight: -docks
    {
        if (!Resolve(entity, ref entity.Comp1, ref entity.Comp2))
            return new NavInterfaceState(SharedRadarConsoleSystem.DefaultMaxRange, null, null);  // Starlight: -docks

        return GetNavState(
            entity,
            entity.Comp2.Coordinates,
            entity.Comp2.LocalRotation);
    }

    public NavInterfaceState GetNavState(
        Entity<RadarConsoleComponent?, TransformComponent?> entity, // Starlight: -docks
        EntityCoordinates coordinates,
        Angle angle)
    {
        if (!Resolve(entity, ref entity.Comp1, ref entity.Comp2))
            return new NavInterfaceState(SharedRadarConsoleSystem.DefaultMaxRange, GetNetCoordinates(coordinates), angle); // Starlight: -docks

        return new NavInterfaceState(
            entity.Comp1.MaxRange,
            GetNetCoordinates(coordinates),
            angle); // Starlight: -docks
    }

    public DockingPortStates GetDockingPortStates() => new(GetAllDocks()); // Starlight

    /// <summary>
    /// Global for all shuttles.
    /// </summary>
    /// <returns></returns>
    public DockingInterfaceState GetDockState()
    {
        // var docks = GetAllDocks(); // Starlight
        return new DockingInterfaceState(); // Starlight: -docks
    }

    /// <summary>
    /// Specific to a particular shuttle.
    /// </summary>
    public ShuttleMapInterfaceState GetMapState(Entity<FTLComponent?> shuttle)
    {
        FTLState ftlState = FTLState.Available;
        StartEndTime stateDuration = default;

        if (Resolve(shuttle, ref shuttle.Comp, false) && shuttle.Comp.LifeStage < ComponentLifeStage.Stopped)
        {
            ftlState = shuttle.Comp.State;
            stateDuration = _shuttle.GetStateTime(shuttle.Comp);
        }

        List<ShuttleBeaconObject>? beacons = null;
        List<ShuttleExclusionObject>? exclusions = null;
        // Starlight - start
        var localMap = Transform(shuttle.Owner).MapID;
        GetBeacons(ref beacons, localMap);
        GetExclusions(ref exclusions, localMap);
        // Starlight - end

        return new ShuttleMapInterfaceState(
            ftlState,
            stateDuration,
            beacons ?? new List<ShuttleBeaconObject>(),
            exclusions ?? new List<ShuttleExclusionObject>());
    }
}
