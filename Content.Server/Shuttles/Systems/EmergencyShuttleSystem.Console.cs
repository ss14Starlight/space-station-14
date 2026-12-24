using System.Threading;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Events;
using Content.Shared.Access;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.DeviceNetwork;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.Popups;
using Content.Shared.Screen.Components;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.Events;
using Content.Shared.Shuttles.Systems;
using Content.Shared.Whitelist;
using Content.Shared._Starlight.Computers.PodConsole;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Shuttles.Systems;

// TODO full game saves
// Move state data into the emergency shuttle component
public sealed partial class EmergencyShuttleSystem
{
    /*
     * Handles the emergency shuttle's console and early launching.
     */

    /// <summary>
    /// Has the emergency shuttle arrived?
    /// </summary>
    public bool EmergencyShuttleArrived { get; private set; }

    public bool EarlyLaunchAuthorized { get; private set; }

    /// <summary>
    /// How much time remaining until the shuttle consoles for emergency shuttles are unlocked?
    /// </summary>
    private float _consoleAccumulator = float.MinValue;

    public float СonsoleAccumulator => _consoleAccumulator;

    /// <summary>
    /// How long after the transit is over to end the round.
    /// </summary>
    private readonly TimeSpan _bufferTime = TimeSpan.FromSeconds(5);

    /// <summary>
    /// <see cref="CCVars.EmergencyShuttleMinTransitTime"/>
    /// </summary>
    public float MinimumTransitTime { get; private set; }

    /// <summary>
    /// <see cref="CCVars.EmergencyShuttleMaxTransitTime"/>
    /// </summary>
    public float MaximumTransitTime { get; private set; }

    /// <summary>
    /// How long it will take for the emergency shuttle to arrive at CentComm.
    /// </summary>
    public float TransitTime;

    /// <summary>
    /// <see cref="CCVars.EmergencyShuttleAuthorizeTime"/>
    /// </summary>
    private float _authorizeTime;

    private CancellationTokenSource? _roundEndCancelToken;

    private static readonly ProtoId<AccessLevelPrototype> EmergencyRepealAllAccess = "EmergencyShuttleRepealAll";
    private static readonly Color DangerColor = Color.Red;

    /// <summary>
    /// Have the emergency shuttles been authorised to launch at CentCom?
    /// </summary>
    private bool _launchedShuttles;

    /// <summary>
    /// Have the emergency shuttles left for CentCom?
    /// </summary>
    public bool ShuttlesLeft;

    /// <summary>
    /// Have we announced the launch?
    /// </summary>
    private bool _announced;

    private void InitializeEmergencyConsole()
    {
        Subs.CVar(ConfigManager, CCVars.EmergencyShuttleMinTransitTime, SetMinTransitTime, true);
        Subs.CVar(ConfigManager, CCVars.EmergencyShuttleMaxTransitTime, SetMaxTransitTime, true);
        Subs.CVar(ConfigManager, CCVars.EmergencyShuttleAuthorizeTime, SetAuthorizeTime, true);
        SubscribeLocalEvent<EmergencyShuttleConsoleComponent, ComponentStartup>(OnEmergencyStartup);
        SubscribeLocalEvent<EmergencyShuttleConsoleComponent, EmergencyShuttleAuthorizeMessage>(OnEmergencyAuthorize);
        SubscribeLocalEvent<EmergencyShuttleConsoleComponent, EmergencyShuttleRepealMessage>(OnEmergencyRepeal);
        SubscribeLocalEvent<EmergencyShuttleConsoleComponent, EmergencyShuttleRepealAllMessage>(OnEmergencyRepealAll);
    }

    private void SetAuthorizeTime(float obj)
    {
        _authorizeTime = obj;
    }

    private void SetMinTransitTime(float obj)
    {
        MinimumTransitTime = obj;
        MaximumTransitTime = Math.Max(MaximumTransitTime, MinimumTransitTime);
    }

    private void SetMaxTransitTime(float obj)
    {
        MaximumTransitTime = Math.Max(MinimumTransitTime, obj);
    }

    private void OnEmergencyStartup(EntityUid uid, EmergencyShuttleConsoleComponent component, ComponentStartup args)
    {
        UpdateConsoleState(uid, component);
    }

    private void UpdateEmergencyConsole(float frameTime)
    {
        // Add some buffer time so eshuttle always first.
        var minTime = -(TransitTime - (_shuttle.DefaultStartupTime + _shuttle.DefaultTravelTime + 1f));

        // TODO: I know this is shit but I already just cleaned up a billion things.

        // This is very cursed spaghetti code. I don't even know what the fuck this is doing or why it exists.
        // But I think it needs to be less than or equal to zero or the shuttle might never leave???
        // TODO Shuttle AAAAAAAAAAAAAAAAAAAAAAAAA
        // Clean this up, just have a single timer with some state system.
        // I.e., dont infer state from the current interval that the accumulator is in???
        minTime = Math.Min(0, minTime); // ????

        if (_consoleAccumulator < minTime)
        {
            return;
        }

        _consoleAccumulator -= frameTime;

        // No early launch but we're under the timer.
        if (!_launchedShuttles && _consoleAccumulator <= _authorizeTime)
        {
            if (!EarlyLaunchAuthorized)
                AnnounceLaunch();
        }

        // Imminent departure
        if (!_launchedShuttles && _consoleAccumulator <= _shuttle.DefaultStartupTime)
        {
            _launchedShuttles = true;

            var dataQuery = AllEntityQuery<StationEmergencyShuttleComponent>();

            while (dataQuery.MoveNext(out var stationUid, out var comp))
            {
                if (!TryComp<ShuttleComponent>(comp.EmergencyShuttle, out var shuttle) ||
                    !TryComp<StationCentcommComponent>(stationUid, out var centcomm))
                {
                    continue;
                }

                if (!Deleted(centcomm.Entity))
                {
                    _shuttle.FTLToDock(comp.EmergencyShuttle.Value, shuttle,
                        centcomm.Entity.Value, _consoleAccumulator, TransitTime,
                        priorityTag: DockTag, // Starlight
                        requiredPriorityTag: DockTag); // Starlight
                    continue;
                }

                if (!Deleted(centcomm.MapEntity))
                {
                    // TODO: Need to get non-overlapping positions.
                    _shuttle.FTLToCoordinates(comp.EmergencyShuttle.Value, shuttle,
                        new EntityCoordinates(centcomm.MapEntity.Value,
                            _random.NextVector2(1000f)), _consoleAccumulator, TransitTime);
                }
            }

            // Starlight - start
            UnlockAllEscapePods();
            // Starlight - end
        }

        var podLaunchQuery = EntityQueryEnumerator<EscapePodComponent, ShuttleComponent>();

        int timeDelay = 0; //starlight, used to stagger arrival times
        while (podLaunchQuery.MoveNext(out var uid, out var pod, out var shuttle))
        {
            // Starlight edit Start: Commented out for evacuation pod planet landing
            // var stationUid = _station.GetOwningStation(uid);

            // if (!TryComp<StationCentcommComponent>(stationUid, out var centcomm) ||
            //     Deleted(centcomm.Entity) ||
            //     pod.LaunchTime == null ||
            // Starlight edit End: Commented out for evacuation pod planet landing
            if (pod.LaunchTime == null || // Starlght Edit: added ``if`` for evacuation pod planet landing
                pod.LaunchTime > _timing.CurTime)
            {
                continue;
            }
            // Starlight edit Start: Commented out for evacuation pod planet landing
            // // Don't dock them. If you do end up doing this then stagger launch.
            // _shuttle.FTLToDock(uid, shuttle, centcomm.Entity.Value, hyperspaceTime: TransitTime + 1 + timeDelay++); //starlight edit, add seconds onto the transit time to ENSURE the emergency shuttle tries to find a dock first
            // Starlight edit End: Commented out for evacuation pod planet landing

            // Starlight Start: Evacuation pod planet landing
            // if (_evacuationPlanetMap == null || _evacuationLandingZone == null)
            //     SetupEvacuationPlanet();
            //
            // if (_evacuationPlanetMap == null || _evacuationLandingZone is not { } evacuationLandingZone)
            // {
            //     Log.Error($"Evacuation pod {ToPrettyString(uid)} failed to setup evacuation planet destination.");
            //     continue;
            // }
            //
            // var angle = _random.NextAngle();
            // var distance = _random.NextFloat(0, PodSpreadRadius);
            // var offset = angle.ToVec() * distance;
            // var landingCoords = evacuationLandingZone.Offset(offset);
            //
            // var rotations = new[]
            // {
            //     Angle.Zero,
            //     Angle.FromDegrees(90),
            //     Angle.FromDegrees(180),
            //     Angle.FromDegrees(270)
            // };
            // var podRotation = _random.Pick(rotations);
            //
            // _shuttle.FTLToCoordinates(
            //     uid,
            //     shuttle,
            //     landingCoords,
            //     podRotation,
            //     startupTime: 0f,
            //     hyperspaceTime: TransitTime + 1 + timeDelay++);

            // RemCompDeferred<EscapePodComponent>(uid);
            LaunchEscapePod(uid, shuttle, TransitTime + 1 + timeDelay); //Starlight edit: Had to move this to an outside function
            timeDelay++;
            // Starlight End: Evacuation pod planet landing
        }

        // Departed
        if (!ShuttlesLeft && _consoleAccumulator <= 0f)
        {
            ShuttlesLeft = true;
            _chatSystem.DispatchGlobalAnnouncement(Loc.GetString("emergency-shuttle-left", ("transitTime", $"{TransitTime:0}")));

            // STARLIGHT: End round immediately when shuttle launches, but add transit time to restart countdown
            var restartTime = TimeSpan.FromSeconds(ConfigManager.GetCVar(CCVars.RoundRestartTime)) + TimeSpan.FromSeconds(TransitTime) + _bufferTime;
            _roundEnd.EndRound(restartTime);
            // STARLIGHT END
        }

        // All the others.
        if (_consoleAccumulator < minTime)
        {
            var query = AllEntityQuery<StationCentcommComponent, TransformComponent>();

            //Starlight edit start - Add ERT shuttles to whitelist on beacon
            // Guarantees that emergency shuttle arrives first before anyone else can FTL.
            while (query.MoveNext(out var comp, out _))
            {
                if (Deleted(comp.Entity) || !comp.MapEntity.HasValue || Deleted(comp.MapEntity))
                    continue;

                var mapId = Transform(comp.MapEntity.Value).MapID;
                if (_shuttle.TryAddFTLDestination(mapId, true, false, false, out var ftlDestinationComponent))
                {
                    var whitelistInst = new EntityWhitelist { Tags = new() { "ERTShuttle" } };
                    _shuttle.SetFTLWhitelist((comp.MapEntity.Value, ftlDestinationComponent), whitelistInst);
                }
            }
        }
            //Starlight-edit end
    }

    #region Starlight

    public void LaunchEscapePod(EntityUid uid, ShuttleComponent shuttle, float traveltime)
    {
        // Starlight edit Start: Commented out for evacuation pod planet landing
        // var stationUid = _station.GetOwningStation(uid);

        // if (!TryComp<StationCentcommComponent>(stationUid, out var centcomm) ||
        //     Deleted(centcomm.Entity) ||
        //     pod.LaunchTime == null ||
        // Starlight edit End: Commented out for evacuation pod planet landing

        // Starlight edit Start: Commented out for evacuation pod planet landing
        // // Don't dock them. If you do end up doing this then stagger launch.
        // _shuttle.FTLToDock(uid, shuttle, centcomm.Entity.Value, hyperspaceTime: TransitTime + 1 + timeDelay++); //starlight edit, add seconds onto the transit time to ENSURE the emergency shuttle tries to find a dock first
        // Starlight edit End: Commented out for evacuation pod planet landing

        // Starlight Start: Evacuation pod planet landing
        EnsureEvacuationPlanet(); // Starlight

        if (_evacuationPlanetMap == null || _evacuationLandingZone is not { } evacuationLandingZone)
        {
            Log.Error($"Evacuation pod {ToPrettyString(uid)} failed to setup evacuation planet destination.");
            return;
        }

        // Starlight - start
        if (!_evacuationPlanetGenerated)
        {
            if (!_pendingEvacuationPodLaunches.Exists(pending => pending.Uid == uid))
                _pendingEvacuationPodLaunches.Add((uid, traveltime));

            RemCompDeferred<EscapePodComponent>(uid);
            return;
        }
        // Starlight - end

        // Starlight - start
        var rotations = new[]
        {
            Angle.Zero,
            Angle.FromDegrees(90),
            Angle.FromDegrees(180),
            Angle.FromDegrees(270)
        };
        var podRotation = _random.Pick(rotations);

        if (GetEvacuationPodLandingCoordinates(uid, evacuationLandingZone, podRotation, out var reservation) is not { } landingCoords)
        {
            Log.Error($"Evacuation pod {ToPrettyString(uid)} could not find a clear landing area.");
            RemCompDeferred<EscapePodComponent>(uid);
            return;
        }
        // Starlight - end

        if (!_shuttle.FTLToCoordinates(
            uid,
            shuttle,
            landingCoords,
            podRotation,
            startupTime: _shuttle.DefaultStartupTime, // Starlight
            hyperspaceTime: traveltime))
        {
            _evacuationPodLandingReservations.Remove((reservation.Position, reservation.Radius));
            _shuttle.ReleaseLandingArea(reservation.LandingArea);
        }
        // Starlight End: Evacuation pod planet landing
        RemCompDeferred<EscapePodComponent>(uid);
    }
    #endregion

    private void OnEmergencyRepealAll(EntityUid uid, EmergencyShuttleConsoleComponent component, EmergencyShuttleRepealAllMessage args)
    {
        var player = args.Actor;

        if (!_reader.FindAccessTags(player).Contains(EmergencyRepealAllAccess))
        {
            Popup.PopupCursor(Loc.GetString("emergency-shuttle-console-denied"), player, PopupType.Medium);
            return;
        }

        if (component.AuthorizedEntities.Count == 0)
            return;

        _logger.Add(LogType.EmergencyShuttle, LogImpact.High, $"Emergency shuttle early launch REPEAL ALL by {args.Actor:user}");
        _chatSystem.DispatchGlobalAnnouncement(Loc.GetString("emergency-shuttle-console-auth-revoked", ("remaining", component.AuthorizationsRequired)));
        component.AuthorizedEntities.Clear();
        UpdateAllEmergencyConsoles();
    }

    private void OnEmergencyRepeal(EntityUid uid, EmergencyShuttleConsoleComponent component, EmergencyShuttleRepealMessage args)
    {
        var player = args.Actor;

        if (!_idSystem.TryFindIdCard(player, out var idCard) || !_reader.IsAllowed(idCard, uid))
        {
            Popup.PopupCursor(Loc.GetString("emergency-shuttle-console-denied"), player, PopupType.Medium);
            return;
        }

        if (!component.AuthorizedEntities.Remove(idCard.Owner))
            return;

        _logger.Add(LogType.EmergencyShuttle, LogImpact.High, $"Emergency shuttle early launch REPEAL by {args.Actor:user}");
        var remaining = component.AuthorizationsRequired - component.AuthorizedEntities.Count;
        _chatSystem.DispatchGlobalAnnouncement(Loc.GetString("emergency-shuttle-console-auth-revoked", ("remaining", remaining)));
        CheckForLaunch(component);
        UpdateAllEmergencyConsoles();
    }

    private void OnEmergencyAuthorize(EntityUid uid, EmergencyShuttleConsoleComponent component, EmergencyShuttleAuthorizeMessage args)
    {
        var player = args.Actor;

        if (!_idSystem.TryFindIdCard(player, out var idCard) || !_reader.IsAllowed(idCard, uid))
        {
            Popup.PopupCursor(Loc.GetString("emergency-shuttle-console-denied"), args.Actor, PopupType.Medium);
            return;
        }

        var idCardUid = idCard.Owner;

        if (component.AuthorizedEntities.ContainsKey(idCardUid))
            return;

        component.AuthorizedEntities[idCardUid] = MetaData(idCard).EntityName;

        _logger.Add(LogType.EmergencyShuttle, LogImpact.High, $"Emergency shuttle early launch AUTH by {args.Actor:user}");
        var remaining = component.AuthorizationsRequired - component.AuthorizedEntities.Count;

        if (remaining > 0)
            _chatSystem.DispatchGlobalAnnouncement(
                Loc.GetString("emergency-shuttle-console-auth-left", ("remaining", remaining)),
                playSound: false, colorOverride: DangerColor);

        if (!CheckForLaunch(component))
            _audio.PlayGlobal("/Audio/Misc/notice1.ogg", Filter.Broadcast(), recordReplay: true);

        UpdateAllEmergencyConsoles();
    }

    private void CleanupEmergencyConsole()
    {
        // Realistically most of this shit needs moving to a station component so each station has their own emergency shuttle
        // and timer and all that jazz so I don't really care about debugging if it works on cleanup vs start.
        _announced = false;
        ShuttlesLeft = false;
        _launchedShuttles = false;
        _consoleAccumulator = float.MinValue;
        EarlyLaunchAuthorized = false;
        EmergencyShuttleArrived = false;
        TransitTime = MinimumTransitTime + ((MaximumTransitTime - MinimumTransitTime) * _random.NextFloat());
        // Round to nearest 10
        TransitTime = MathF.Round(TransitTime / 10f) * 10f;
        AssignCentcommStarMapCoordinates(); // Starlight

        // Starlight Start: Evacuation pod planet landing
        // Clear round-local evacuation planet state so stale map entity IDs are not reused next round.
        _evacuationPlanetMap = null;
        _evacuationLandingZone = null;
        // Starlight End
    }

    private void UpdateAllEmergencyConsoles()
    {
        var query = AllEntityQuery<EmergencyShuttleConsoleComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            UpdateConsoleState(uid, comp);
        }
    }

    private void UpdateConsoleState(EntityUid uid, EmergencyShuttleConsoleComponent component)
    {
        var auths = new List<string>();

        foreach (var auth in component.AuthorizedEntities.Values)
        {
            auths.Add(auth);
        }

        if (_uiSystem.HasUi(uid, EmergencyConsoleUiKey.Key))
            _uiSystem.SetUiState(
                uid,
                EmergencyConsoleUiKey.Key,
                new EmergencyConsoleBoundUserInterfaceState()
                {
                    EarlyLaunchTime = EarlyLaunchAuthorized ? _timing.CurTime + TimeSpan.FromSeconds(_consoleAccumulator) : null,
                    Authorizations = auths,
                    AuthorizationsRequired = component.AuthorizationsRequired,
                }
            );
    }

    private bool CheckForLaunch(EmergencyShuttleConsoleComponent component)
    {
        if (component.AuthorizedEntities.Count < component.AuthorizationsRequired || EarlyLaunchAuthorized)
            return false;

        EarlyLaunch();
        return true;
    }

    /// <summary>
    /// Attempts to early launch the emergency shuttle if not already done.
    /// </summary>
    public bool EarlyLaunch(ICommonSession? session = null) // Starlight edit
    {
        if (EarlyLaunchAuthorized || !EmergencyShuttleArrived || _consoleAccumulator <= _authorizeTime) return false;

        _logger.Add(LogType.EmergencyShuttle, LogImpact.High, $"Emergency shuttle launch authorized{(session is not null ? $" by {session.Name}." : ".")}"); // Starlight edit
        _consoleAccumulator = _authorizeTime;
        EarlyLaunchAuthorized = true;
        RaiseLocalEvent(new EmergencyShuttleAuthorizedEvent());
        AnnounceLaunch();
        UpdateAllEmergencyConsoles();

        var time = TimeSpan.FromSeconds(_authorizeTime);
        // Starlight begin
        var shuttles = GetShuttles();
        foreach (var shuttle in shuttles)
        {
            if (shuttle is null || !TryComp<DeviceNetworkComponent>(shuttle, out var net)) continue;
            // Starlight end
            var payload = new NetworkPayload
            {
                [ShuttleTimerMasks.ShuttleMap] = shuttle,
                [ShuttleTimerMasks.SourceMap] = _roundEnd.GetStation(),
                [ShuttleTimerMasks.DestMap] = _roundEnd.GetCentcomm(),
                [ShuttleTimerMasks.ShuttleTime] = time,
                [ShuttleTimerMasks.SourceTime] = time,
                [ShuttleTimerMasks.DestTime] = time + TimeSpan.FromSeconds(TransitTime),
                [ShuttleTimerMasks.Docked] = true
            };
            _deviceNetworkSystem.QueuePacket(shuttle.Value, null, payload, net.TransmitFrequency);
        }

        return true;
    }

    private void AnnounceLaunch()
    {
        if (_announced) return;

        _announced = true;
        _chatSystem.DispatchGlobalAnnouncement(
            Loc.GetString("emergency-shuttle-launch-time", ("consoleAccumulator", $"{_consoleAccumulator:0}")),
            playSound: false,
            colorOverride: DangerColor);

        _audio.PlayGlobal("/Audio/Misc/notice1.ogg", Filter.Broadcast(), recordReplay: true);
    }

    public bool DelayEmergencyRoundEnd()
    {
        if (_roundEndCancelToken == null)
            return false;

        _roundEndCancelToken?.Cancel();
        _roundEndCancelToken = null;
        return true;
    }
}
