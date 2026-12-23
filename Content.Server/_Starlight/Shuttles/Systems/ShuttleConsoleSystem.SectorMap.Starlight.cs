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
    [Dependency] private Content.Server._Starlight.Shuttles.Systems.SectorCoordinateSystem _sectorCoordinates = default!;
    [Dependency] private DockingSystem _dockingSystem = default!;
    [Dependency] private SalvageSystem _salvage = default!;

    private void PopulateSectorMapState(EntityUid consoleUid, EntityUid shuttleUid, ShuttleMapInterfaceState state)
    {
        state.SectorDestinations = _sectorCoordinates.GetVisibleDestinations(consoleUid, shuttleUid);
        state.SectorRange = _shuttle.GetFTLRange(shuttleUid);
        state.SectorMinimumTravelTime = _shuttle.DefaultArrivalTime;

        state.IsSectorTravelling = false;
        state.CanSectorAbort = false;
        state.SectorTravelTargetName = null;
        if (TryComp(shuttleUid, out FTLComponent? ftl) &&
            ftl.State is FTLState.Starting or FTLState.Travelling or FTLState.Arriving)
        {
            if (!ftl.HasSectorTravelRoute &&
                ftl.SourceMapUid is { } sourceMapUid &&
                ftl.TargetCoordinates.IsValid(EntityManager))
            {
                var targetMapUid = _mapSystem.GetMap(_transform.GetMapId(ftl.TargetCoordinates));
                _shuttle.CacheSectorTravelRoute(shuttleUid, sourceMapUid, targetMapUid);
            }

            if (ftl.HasSectorTravelRoute)
            {
                state.CurrentSectorPosition = ftl.SectorTravelStart;
                state.HasSectorPosition = true;
                state.IsSectorTravelling = true;
                state.CanSectorAbort =
                    ftl.State is FTLState.Travelling or FTLState.Arriving &&
                    (!ftl.SectorAbortInProgress ||
                        ftl is { State: FTLState.Arriving, FTLExclusionArrivalWarningLogged: true });
                state.SectorTravelStart = ftl.SectorTravelStart;
                state.SectorTravelTarget = ftl.SectorTravelTarget;
                state.SectorTravelTargetName = ftl.SectorTravelTargetName;
                state.SectorTravelTime = _shuttle.GetSectorTravelTimeWindow(ftl);
                return;
            }
        }

        if (Transform(shuttleUid).MapUid is not { } mapUid ||
            !_sectorCoordinates.TryGetMapCoordinate(mapUid, out var coordinate)) return;
        state.CurrentSectorPosition = coordinate;
        state.HasSectorPosition = true;
    }

    private void OnSectorMapDestinationMessage(
        Entity<ShuttleConsoleComponent> ent,
        ref ShuttleConsoleSectorMapDestinationMessage args)
    {
        var target = GetEntity(args.Destination);
        if (TryComp(target, out MapComponent? map))
        {
            if (map.MapInitialized)
                StartSectorMapDestinationFTL(ent, target);
            return;
        }

        var consoleUid = GetDroneConsole(ent.Owner);
        if (consoleUid is not { } console)
            return;

        var shuttleUid = _xformQuery.GetComponent(console).GridUid;
        if (shuttleUid is not { } shuttleGridUid ||
            !TryComp(shuttleGridUid, out ShuttleComponent? shuttle) ||
            !TryComp(target, out SectorMapDestinationComponent? destination) ||
            !TryComp(target, out SectorMapLocationComponent? location))
            return;

        if (destination.GeneratedMap is { } generatedMap)
        {
            StartSectorMapDestinationFTL(ent, generatedMap);
            return;
        }

        if (destination.IsGenerating ||
            !_sectorCoordinates.IsWithinRange(shuttleGridUid, location.Coordinates) ||
            (destination.RequiresCoordinateDisk || location.Hidden) &&
            !_sectorCoordinates.CanRevealDestination(console, target))
        {
            return;
        }

        if (!_shuttle.CanFTL(shuttleGridUid, out var reason))
        {
            _sawmill.Error($"Sector FTL attempt cancelled: {reason}");
            return;
        }

        if (!_salvage.TryGenerateExpeditionDestination(target, generatedMap =>
            {
                if (generatedMap is not { } mapUid)
                {
                    _sawmill.Error("Expedition map generation failed before sector FTL could start.");
                    RefreshShuttleConsoles(shuttleGridUid);
                    return;
                }

                StartSectorMapDestinationFTL(ent, mapUid);
            }))
        {
        }
    }

    private void StartSectorMapDestinationFTL(
        Entity<ShuttleConsoleComponent> ent,
        EntityUid targetMap)
    {
        if (!TryComp(targetMap, out MapComponent? map) ||
            !map.MapInitialized ||
            (TryComp(targetMap, out SalvageExpeditionComponent? expedition) &&
                !expedition.SectorMapGenerationComplete) ||
            !_sectorCoordinates.TryGetMapCoordinate(targetMap, out _))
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
            _sawmill.Error($"Sector FTL attempt cancelled: {reason}");
            return;
        }

        if (!_shuttle.CanFTLTo(shuttleGridUid, map.MapId, ent.Owner) ||
            !_sectorCoordinates.IsWithinRange(shuttleGridUid, targetMap))
        {
            _sawmill.Error("Sector FTL destination is unavailable or out of range.");
            return;
        }

        if (TryComp<SectorMapLocationComponent>(targetMap, out var location) && location.IsStation)
        {
            if (_sectorCoordinates.GetStationDock(targetMap) is { } stationGrid)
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

        if (_sectorCoordinates.IsCentcommMap(targetMap))
        {
            if (_sectorCoordinates.GetStationDock(targetMap) is { } centcommGrid)
            {
                StartSectorDockingFTL(ent.Owner, shuttleGridUid, shuttle, centcommGrid, isCentcomm: true);
                return;
            }

            ConsoleFTL(ent, new EntityCoordinates(targetMap, Vector2.Zero), Angle.Zero, map.MapId);
            return;
        }

        if (_sectorCoordinates.TryGetBeaconCoordinates(targetMap, out var beaconCoordinates))
        {
            ConsoleFTL(ent, beaconCoordinates, Angle.Zero, map.MapId);
            return;
        }

        if (_sectorCoordinates.GetStationDock(targetMap) is { } dockGrid)
        {
            StartSectorDockingFTL(ent.Owner, shuttleGridUid, shuttle, dockGrid, isCentcomm: false);
            return;
        }

        ConsoleFTL(ent, new EntityCoordinates(targetMap, Vector2.Zero), Angle.Zero, map.MapId);
    }

    private void OnSectorMapPointMessage(
        Entity<ShuttleConsoleComponent> ent,
        ref ShuttleConsoleSectorMapPointMessage args)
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
            _sawmill.Error($"Sector FTL attempt cancelled: {reason}");
            return;
        }

        if (!_sectorCoordinates.IsWithinRange(shuttleUid.Value, args.Coordinates))
        {
            _sawmill.Error("Sector FTL destination is out of range.");
            return;
        }

        var mapUid = _sectorCoordinates.GetOrCreateEmptySpaceMap(args.Coordinates);
        var mapId = Comp<MapComponent>(mapUid).MapId;
        ConsoleFTL(ent, new EntityCoordinates(mapUid, Vector2.Zero), Angle.Zero, mapId);
    }

    private void OnSectorMapAbortMessage(
        Entity<ShuttleConsoleComponent> ent,
        ref ShuttleConsoleSectorMapAbortMessage args)
    {
        var consoleUid = GetDroneConsole(ent.Owner);
        if (consoleUid == null)
            return;

        var shuttleUid = _xformQuery.GetComponent(consoleUid.Value).GridUid;
        if (!TryComp(shuttleUid, out FTLComponent? ftl) ||
            !ftl.HasSectorTravelRoute ||
            (ftl.State != FTLState.Travelling && ftl.State != FTLState.Arriving) ||
            (ftl.SectorAbortInProgress &&
                !(ftl.State == FTLState.Arriving && ftl.FTLExclusionArrivalWarningLogged)) ||
            ftl.SectorTravelTargetMapUid is not { } targetMapUid)
            return;

        var sourcePosition = ftl.SectorTravelStart;
        var targetPosition = ftl.SectorTravelTarget;
        var progress = ftl.State == FTLState.Arriving && ftl.FTLExclusionArrivalWarningLogged
            ? 1f
            : _shuttle.GetSectorTravelProgress(ftl);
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

        var abortPosition = SectorCoordinate.FromVector2(Vector2.Lerp(
            sourcePosition.ToVector2(),
            targetPosition.ToVector2(),
            Math.Clamp(progress, 0f, 1f)));
        var emptyMapUid = _sectorCoordinates.GetOrCreateEmptySpaceMap(abortPosition);
        var landingCoordinates = new EntityCoordinates(emptyMapUid, Vector2.Zero);
        var previousTargetMapUid = _transform.GetMap(ftl.TargetCoordinates);

        if (!IsFTLFree(shuttleUid.Value, landingCoordinates, Angle.Zero, checkRange: false))
        {
            _sawmill.Error("Sector abort landing is occupied or inside an exclusion zone.");
            return;
        }

        var landingWasReserved = _sectorCoordinates.IsEmptySpaceMapReservedByShuttle(emptyMapUid, shuttleUid.Value);
        if (!_sectorCoordinates.TryReserveEmptySpaceMapLanding(emptyMapUid, shuttleUid.Value))
        {
            _sawmill.Error("Sector abort landing is already reserved.");
            return;
        }

        if (!_shuttle.AbortFTLToCoordinates(shuttleUid.Value, landingCoordinates))
        {
            if (!landingWasReserved)
                _sectorCoordinates.ReleaseEmptySpaceMapLanding(emptyMapUid, shuttleUid.Value);
            return;
        }

        if (previousTargetMapUid is { } oldMapUid && oldMapUid != emptyMapUid)
            _sectorCoordinates.ReleaseEmptySpaceMapLanding(oldMapUid, shuttleUid.Value);

        if (HasComp<SalvageExpeditionComponent>(targetMapUid))
            _salvage.FailSalvageExpeditionFromSectorAbort(targetMapUid);
    }

    private void StartSectorDockingFTL(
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
            _sawmill.Error("Unable to find a sector FTL docking approach.");
            return;
        }

        if (!IsFTLExclusionFree(approachCoordinates))
        {
            _sawmill.Error("Sector FTL approach is inside an exclusion zone.");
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
        if (_sectorCoordinates.ConsumeCoordinateDiskForDestination(consoleUid, destinationMapUid))
            RefreshShuttleConsoles(shuttleUid);
    }
}
