// ReSharper disable CheckNamespace

using System;
using System.Numerics;
using Content.Server._Starlight.Shuttles.Components;
using Content.Server.Salvage;
using Content.Server.Salvage.Expeditions;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Events;
using Content.Shared._Starlight.Shuttles;
using Content.Shared._Starlight.Shuttles.Events;
using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.Events;
using Content.Shared.Shuttles.Systems;
using Content.Shared.Shuttles.UI.MapObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;

namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleConsoleSystem
{
    [Dependency] private Content.Server._Starlight.Shuttles.Systems.StarMapCoordinateSystem _starMapCoordinates = default!;
    [Dependency] private DockingSystem _dockingSystem = default!;
    [Dependency] private SalvageSystem _salvage = default!;

    private void PopulateStarMapState(EntityUid consoleUid, EntityUid shuttleUid, ShuttleMapInterfaceState state)
    {
        state.StarMapDestinations = _starMapCoordinates.GetVisibleDestinations(consoleUid, shuttleUid);
        state.StarMapRange = _shuttle.GetFTLRange(shuttleUid);
        state.StarMapMinimumTravelTime = _shuttle.DefaultArrivalTime;

        state.IsStarMapTravelling = false;
        state.CanStarMapAbort = false;
        state.StarMapTravelTargetName = null;
        if (TryComp(shuttleUid, out FTLComponent? ftl) &&
            ftl.State is FTLState.Starting or FTLState.Travelling or FTLState.Arriving)
        {
            if (!ftl.HasStarMapTravelRoute &&
                ftl.SourceMapUid is { } sourceMapUid &&
                ftl.TargetCoordinates.IsValid(EntityManager))
            {
                var targetMapUid = _mapSystem.GetMap(_transform.GetMapId(ftl.TargetCoordinates));
                _shuttle.CacheStarMapTravelRoute(shuttleUid, sourceMapUid, targetMapUid);
            }

            if (ftl.HasStarMapTravelRoute)
            {
                state.CurrentStarMapPosition = ftl.StarMapTravelStart;
                state.HasStarMapPosition = true;
                state.IsStarMapTravelling = true;
                state.CanStarMapAbort =
                    ftl.State is FTLState.Travelling or FTLState.Arriving &&
                    (!ftl.StarMapAbortInProgress ||
                        ftl is { State: FTLState.Arriving, FTLExclusionArrivalWarningLogged: true });
                state.StarMapTravelStart = ftl.StarMapTravelStart;
                state.StarMapTravelTarget = ftl.StarMapTravelTarget;
                state.StarMapTravelTargetName = ftl.StarMapTravelTargetName;
                state.StarMapTravelTime = _shuttle.GetStarMapTravelTimeWindow(ftl);
                return;
            }
        }

        if (Transform(shuttleUid).MapUid is not { } mapUid ||
            !_starMapCoordinates.TryGetMapCoordinate(mapUid, out var coordinate)) return;
        state.CurrentStarMapPosition = coordinate;
        state.HasStarMapPosition = true;
    }

    private void OnStarMapDestinationMessage(
        Entity<ShuttleConsoleComponent> ent,
        ref ShuttleConsoleStarMapDestinationMessage args)
    {
        var target = GetEntity(args.Destination);
        if (TryComp(target, out MapComponent? map))
        {
            if (map.MapInitialized)
                StartStarMapDestinationFTL(ent, target);
            return;
        }

        var consoleUid = GetDroneConsole(ent.Owner);
        if (consoleUid is not { } console)
            return;

        var shuttleUid = _xformQuery.GetComponent(console).GridUid;
        if (shuttleUid is not { } shuttleGridUid ||
            !TryComp(shuttleGridUid, out ShuttleComponent? shuttle) ||
            !TryComp(target, out StarMapDestinationComponent? destination) ||
            !TryComp(target, out StarMapLocationComponent? location))
            return;

        if (destination.GeneratedMap is { } generatedMap)
        {
            StartStarMapDestinationFTL(ent, generatedMap);
            return;
        }

        if (destination.IsGenerating ||
            !_starMapCoordinates.IsWithinRange(shuttleGridUid, location.Coordinates) ||
            (destination.RequiresCoordinateDisk || location.Hidden) &&
            !_starMapCoordinates.CanRevealDestination(console, target))
        {
            return;
        }

        if (!_shuttle.CanFTL(shuttleGridUid, out var reason))
        {
            _sawmill.Error($"Star-map FTL attempt cancelled: {reason}");
            return;
        }

        if (!_salvage.TryGenerateExpeditionDestination(target, generatedMap =>
            {
                if (generatedMap is not { } mapUid)
                {
                    _sawmill.Error("Expedition map generation failed before star-map FTL could start.");
                    RefreshShuttleConsoles(shuttleGridUid);
                    return;
                }

                StartStarMapDestinationFTL(ent, mapUid);
            }))
        {
        }
    }

    private void StartStarMapDestinationFTL(
        Entity<ShuttleConsoleComponent> ent,
        EntityUid targetMap)
    {
        if (!TryComp(targetMap, out MapComponent? map) ||
            !map.MapInitialized ||
            (TryComp(targetMap, out SalvageExpeditionComponent? expedition) &&
                !expedition.StarMapGenerationComplete) ||
            !_starMapCoordinates.TryGetMapCoordinate(targetMap, out _))
            return;

        var consoleUid = GetDroneConsole(ent.Owner);
        if (consoleUid is not { } console)
            return;

        var shuttleUid = _xformQuery.GetComponent(console).GridUid;
        if (shuttleUid is not { } shuttleGridUid ||
            !TryComp(shuttleGridUid, out ShuttleComponent? shuttle))
            return;

        if (!_shuttle.CanFTL(shuttleGridUid, out var reason))
        {
            _sawmill.Error($"Star-map FTL attempt cancelled: {reason}");
            return;
        }

        if (!_shuttle.CanFTLTo(shuttleGridUid, map.MapId, ent.Owner) ||
            !_starMapCoordinates.IsWithinRange(shuttleGridUid, targetMap))
        {
            _sawmill.Error("Star-map FTL destination is unavailable or out of range.");
            return;
        }

        if (TryComp<StarMapLocationComponent>(targetMap, out var location) && location.IsStation)
        {
            if (_starMapCoordinates.GetStationDock(targetMap) is { } stationGrid)
            {
                if (!_shuttle.TryGetFTLProximityCoordinates(
                        shuttleGridUid,
                        stationGrid,
                        out var stationCoordinates,
                        out var stationAngle))
                {
                    _sawmill.Error("Unable to find a safe non-docking approach to the station.");
                    return;
                }

                ConsoleFTL(ent, stationCoordinates, stationAngle, map.MapId);
                return;
            }
        }

        if (_starMapCoordinates.IsCentcommMap(targetMap))
        {
            if (_starMapCoordinates.GetStationDock(targetMap) is { } centcommGrid)
            {
                StartStarMapDockingFTL(ent.Owner, shuttleGridUid, shuttle, centcommGrid, isCentcomm: true);
                return;
            }

            ConsoleFTL(ent, new EntityCoordinates(targetMap, Vector2.Zero), Angle.Zero, map.MapId);
            return;
        }

        if (_starMapCoordinates.TryGetBeaconCoordinates(targetMap, out var beaconCoordinates))
        {
            ConsoleFTL(ent, beaconCoordinates, Angle.Zero, map.MapId);
            return;
        }

        if (_starMapCoordinates.GetStationDock(targetMap) is { } dockGrid)
        {
            StartStarMapDockingFTL(ent.Owner, shuttleGridUid, shuttle, dockGrid, isCentcomm: false);
            return;
        }

        ConsoleFTL(ent, new EntityCoordinates(targetMap, Vector2.Zero), Angle.Zero, map.MapId);
    }

    private void OnStarMapPointMessage(
        Entity<ShuttleConsoleComponent> ent,
        ref ShuttleConsoleStarMapPointMessage args)
    {
        if (!args.Coordinates.IsFinite)
            return;

        var consoleUid = GetDroneConsole(ent.Owner);
        if (consoleUid == null)
            return;

        var shuttleUid = _xformQuery.GetComponent(consoleUid.Value).GridUid;
        if (!TryComp(shuttleUid, out ShuttleComponent? shuttle))
            return;

        if (!_shuttle.CanFTL(shuttleUid.Value, out var reason))
        {
            _sawmill.Error($"Star-map FTL attempt cancelled: {reason}");
            return;
        }

        if (!_starMapCoordinates.IsWithinRange(shuttleUid.Value, args.Coordinates))
        {
            _sawmill.Error("Star-map FTL destination is out of range.");
            return;
        }

        var mapUid = _starMapCoordinates.GetOrCreateEmptySpaceMap(args.Coordinates);
        var mapId = Comp<MapComponent>(mapUid).MapId;
        ConsoleFTL(ent, new EntityCoordinates(mapUid, Vector2.Zero), Angle.Zero, mapId);
    }

    private void OnStarMapAbortMessage(
        Entity<ShuttleConsoleComponent> ent,
        ref ShuttleConsoleStarMapAbortMessage args)
    {
        var consoleUid = GetDroneConsole(ent.Owner);
        if (consoleUid == null)
            return;

        var shuttleUid = _xformQuery.GetComponent(consoleUid.Value).GridUid;
        if (!TryComp(shuttleUid, out FTLComponent? ftl) ||
            !ftl.HasStarMapTravelRoute ||
            (ftl.State != FTLState.Travelling && ftl.State != FTLState.Arriving) ||
            (ftl.StarMapAbortInProgress &&
                !(ftl.State == FTLState.Arriving && ftl.FTLExclusionArrivalWarningLogged)) ||
            ftl.StarMapTravelTargetMapUid is not { } targetMapUid)
            return;

        var sourcePosition = ftl.StarMapTravelStart;
        var targetPosition = ftl.StarMapTravelTarget;
        var progress = ftl.State == FTLState.Arriving && ftl.FTLExclusionArrivalWarningLogged
            ? 1f
            : _shuttle.GetStarMapTravelProgress(ftl);
        if (!float.IsFinite(progress))
            progress = 0f;
        var routeDistance = sourcePosition.DistanceTo(targetPosition);
        if (routeDistance > 0f)
        {
            // Keep a diversion distinct from both route endpoints.
            var minimumSeparation = MathF.Min(0.02f, routeDistance / 2f);
            var minimumProgress = minimumSeparation / routeDistance;
            progress = Math.Clamp(progress, minimumProgress, 1f - minimumProgress);
        }

        var abortPosition = StarMapCoordinate.FromVector2(Vector2.Lerp(
            sourcePosition.ToVector2(),
            targetPosition.ToVector2(),
            Math.Clamp(progress, 0f, 1f)));
        var emptyMapUid = _starMapCoordinates.GetOrCreateEmptySpaceMap(abortPosition);
        var landingCoordinates = new EntityCoordinates(emptyMapUid, Vector2.Zero);
        var previousTargetMapUid = _transform.GetMap(ftl.TargetCoordinates);

        if (!IsFTLFree(shuttleUid.Value, landingCoordinates, Angle.Zero, checkRange: false))
        {
            _sawmill.Error("Star-map abort landing is occupied or inside an exclusion zone.");
            return;
        }

        var landingWasReserved = _starMapCoordinates.IsEmptySpaceMapReservedByShuttle(emptyMapUid, shuttleUid.Value);
        if (!_starMapCoordinates.TryReserveEmptySpaceMapLanding(emptyMapUid, shuttleUid.Value))
        {
            _sawmill.Error("Star-map abort landing is already reserved.");
            return;
        }

        if (!_shuttle.AbortFTLToCoordinates(shuttleUid.Value, landingCoordinates))
        {
            if (!landingWasReserved)
                _starMapCoordinates.ReleaseEmptySpaceMapLanding(emptyMapUid, shuttleUid.Value);
            return;
        }

        if (previousTargetMapUid is { } oldMapUid && oldMapUid != emptyMapUid)
            _starMapCoordinates.ReleaseEmptySpaceMapLanding(oldMapUid, shuttleUid.Value);

        if (HasComp<SalvageExpeditionComponent>(targetMapUid))
            _salvage.FailSalvageExpeditionFromStarMapAbort(targetMapUid);
    }

    private void StartStarMapDockingFTL(
        EntityUid consoleUid,
        EntityUid shuttleUid,
        ShuttleComponent shuttle,
        EntityUid targetGrid,
        bool isCentcomm)
    {
        var tagEv = new FTLTagEvent();
        RaiseLocalEvent(shuttleUid, ref tagEv);

        const string EmergencyDockTag = "DockEmergency";
        var isEmergencyShuttle = HasComp<EmergencyShuttleComponent>(shuttleUid);
        var priorityTag = isEmergencyShuttle ? EmergencyDockTag : tagEv.Tag;
        var excludedPriorityTag = isCentcomm && !isEmergencyShuttle ? EmergencyDockTag : null;
        var requiredPriorityTag = isCentcomm && isEmergencyShuttle ? EmergencyDockTag : null;

        EntityCoordinates approachCoordinates;
        Angle approachAngle;
        var dockingConfig = _dockingSystem.GetFTLDockingConfig(
            shuttleUid,
            targetGrid,
            priorityTag,
            excludedPriorityTag,
            requiredPriorityTag);
        if (dockingConfig is { } config)
        {
            approachCoordinates = config.Coordinates;
            approachAngle = config.Angle;
        }
        else if (!_shuttle.TryGetFTLProximityCoordinates(
            shuttleUid,
            targetGrid,
            out approachCoordinates,
            out approachAngle))
        {
            _sawmill.Error("Unable to find a star-map FTL docking approach.");
            return;
        }

        if (!IsFTLExclusionFree(approachCoordinates))
        {
            _sawmill.Error("Star-map FTL approach is inside an exclusion zone.");
            return;
        }

        var travelStart = new ShuttleConsoleFTLTravelStartEvent(consoleUid);
        RaiseLocalEvent(ref travelStart);

        _shuttle.FTLToDock(
            shuttleUid,
            shuttle,
            targetGrid,
            priorityTag: priorityTag,
            excludedPriorityTag: excludedPriorityTag,
            requiredPriorityTag: requiredPriorityTag,
            fallbackCoordinates: approachCoordinates,
            fallbackAngle: approachAngle);

        if (!TryComp(shuttleUid, out FTLComponent? ftl) ||
            Transform(targetGrid).MapUid is not { } destinationMapUid)
            return;

        ftl.ValidateFTLExclusionOnArrival = true;
        if (_starMapCoordinates.ConsumeCoordinateDiskForDestination(consoleUid, destinationMapUid))
            RefreshShuttleConsoles(shuttleUid);
    }
}
