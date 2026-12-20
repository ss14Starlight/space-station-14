using System.Linq;
using System.Numerics;
using Content.Server.Shuttles.Components;
using Content.Shared.Station.Components;
using Content.Shared.Tag;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

// ReSharper disable CheckNamespace
namespace Content.Server.Shuttles.Systems;

public sealed partial class EmergencyShuttleSystem
{
    private const int EmergencyShuttleLandingSearchRings = 12;
    private const int EmergencyShuttleLandingSearchDirections = 32;
    private const float EmergencyShuttleLandingSearchStep = 8f;
    internal const float EmergencyShuttleLandingClearance = 2f;
    private static readonly ProtoId<TagPrototype> _arrivalDockTag = "DockArrivals";

    private void TryPlaceEmergencyShuttleFallback(EntityUid stationUid, EntityUid shuttleUid, EntityUid targetGrid)
    {
        if (!TryComp<MapGridComponent>(targetGrid, out var targetGridComponent))
            return;

        var targetXform = Transform(targetGrid);
        if (targetXform.MapUid is not { } mapUid || !mapUid.IsValid())
            return;

        var mapId = targetXform.MapID;
        var stationGrids = new List<EntityUid> { targetGrid };
        var seenStationGrids = new HashSet<EntityUid> { targetGrid };

        if (TryComp<StationDataComponent>(stationUid, out var stationData))
        {
            void AddStationGrid(EntityUid gridUid)
            {
                if (!seenStationGrids.Add(gridUid) ||
                    !TryComp<MapGridComponent>(gridUid, out _) ||
                    !TryComp(gridUid, out TransformComponent? gridXform) ||
                    gridXform.MapUid != mapUid)
                    return;

                stationGrids.Add(gridUid);
            }

            foreach (var gridUid in stationData.MainGrids) AddStationGrid(gridUid);

            foreach (var gridUid in stationData.Grids) AddStationGrid(gridUid);
        }

        var shuttleRadius = _shuttle.GetLandingRadius(shuttleUid);
        var intersectingGrids = new List<Entity<MapGridComponent>>();

        if (TryPlaceEmergencyShuttleNearPriorityDock(
            shuttleUid,
            stationGrids,
            mapUid,
            mapId,
            shuttleRadius,
            DockTag,
            intersectingGrids))
            return;

        if (TryPlaceEmergencyShuttleNearPriorityDock(
            shuttleUid,
            stationGrids,
            mapUid,
            mapId,
            shuttleRadius,
            _arrivalDockTag,
            intersectingGrids))
            return;

        var stationBounds = _transformSystem.GetWorldMatrix(targetXform).TransformBox(targetGridComponent.LocalAABB);
        foreach (var gridUid in stationGrids)
        {
            var grid = Comp<MapGridComponent>(gridUid);
            var gridBounds = _transformSystem.GetWorldMatrix(Transform(gridUid)).TransformBox(grid.LocalAABB);
            if (TryPlaceEmergencyShuttleNearAnchor(
                shuttleUid,
                mapUid,
                mapId,
                gridBounds.Center,
                shuttleRadius,
                intersectingGrids))
                return;
        }

        if (TryPlaceEmergencyShuttleOutsideAllGrids(
            shuttleUid,
            mapUid,
            mapId,
            stationBounds.Center,
            shuttleRadius,
            intersectingGrids))
            return;

        Log.Error($"Unable to find a clear emergency shuttle fallback position for {ToPrettyString(shuttleUid)}.");
    }

    private bool TryPlaceEmergencyShuttleNearPriorityDock(
        EntityUid shuttleUid,
        IReadOnlyList<EntityUid> stationGrids,
        EntityUid mapUid,
        MapId mapId,
        float shuttleRadius,
        ProtoId<TagPrototype> priorityTag,
        List<Entity<MapGridComponent>> intersectingGrids)
    {
        foreach (var gridUid in stationGrids)
        foreach (var (dockUid, _) in _dock.GetDocks(gridUid))
        {
            if (!TryComp<PriorityDockComponent>(dockUid, out var priorityDock) ||
                priorityDock.Tag != priorityTag)
                continue;

            var anchor = _transformSystem.GetWorldPosition(Transform(dockUid));
            if (TryPlaceEmergencyShuttleNearAnchor(
                shuttleUid,
                mapUid,
                mapId,
                anchor,
                shuttleRadius,
                intersectingGrids))
                return true;
        }

        return false;
    }

    private bool TryPlaceEmergencyShuttleNearAnchor(
        EntityUid shuttleUid,
        EntityUid mapUid,
        MapId mapId,
        Vector2 anchor,
        float shuttleRadius,
        List<Entity<MapGridComponent>> intersectingGrids)
    {
        for (var ring = 0; ring < EmergencyShuttleLandingSearchRings; ring++)
        {
            var distance = shuttleRadius + EmergencyShuttleLandingClearance +
                (ring * EmergencyShuttleLandingSearchStep);

            for (var directionIndex = 0; directionIndex < EmergencyShuttleLandingSearchDirections; directionIndex++)
            {
                var direction = Angle.FromDegrees(360f * directionIndex / EmergencyShuttleLandingSearchDirections).ToVec();
                var position = anchor + (direction * distance);
                if (!IsEmergencyShuttleLandingAreaClear(shuttleUid, mapId, position, intersectingGrids))
                    continue;

                _transformSystem.SetCoordinates(
                    shuttleUid,
                    Transform(shuttleUid),
                    new EntityCoordinates(mapUid, position),
                    Angle.Zero);
                return true;
            }
        }

        return false;
    }

    private bool TryPlaceEmergencyShuttleOutsideAllGrids(
        EntityUid shuttleUid,
        EntityUid mapUid,
        MapId mapId,
        Vector2 anchor,
        float shuttleRadius,
        List<Entity<MapGridComponent>> intersectingGrids)
    {
        var furthestGridDistance = 0f;
        var gridQuery = EntityQueryEnumerator<MapGridComponent, TransformComponent>();
        while (gridQuery.MoveNext(out var gridUid, out var grid, out var gridXform))
        {
            if (gridUid == shuttleUid || gridXform.MapUid != mapUid)
                continue;

            var gridBounds = _transformSystem.GetWorldMatrix(gridXform).TransformBox(grid.LocalAABB);
            var gridRadius = Vector2.Distance(anchor, gridBounds.Center) + (gridBounds.Size.Length() / 2f);
            furthestGridDistance = MathF.Max(furthestGridDistance, gridRadius);
        }

        var distance = furthestGridDistance + shuttleRadius + (EmergencyShuttleLandingClearance * 2f) + 1f;
        for (var attempt = 0; attempt < EmergencyShuttleLandingSearchRings; attempt++)
        {
            var position = anchor + new Vector2(distance + (attempt * EmergencyShuttleLandingSearchStep), 0f);
            if (!IsEmergencyShuttleLandingAreaClear(shuttleUid, mapId, position, intersectingGrids))
                continue;

            _transformSystem.SetCoordinates(
                shuttleUid,
                Transform(shuttleUid),
                new EntityCoordinates(mapUid, position),
                Angle.Zero);
            return true;
        }

        return false;
    }

    private bool IsEmergencyShuttleLandingAreaClear(
        EntityUid shuttleUid,
        MapId mapId,
        Vector2 position,
        List<Entity<MapGridComponent>> intersectingGrids)
    {
        var landingBounds = _shuttle.GetLandingAreaBounds(shuttleUid, position, Angle.Zero).Enlarged(EmergencyShuttleLandingClearance);

        intersectingGrids.Clear();
        _mapSystem.FindGridsIntersecting(
            mapId,
            landingBounds,
            ref intersectingGrids,
            false,
            false);

        return intersectingGrids.All(grid => grid.Owner == shuttleUid);
    }
}
