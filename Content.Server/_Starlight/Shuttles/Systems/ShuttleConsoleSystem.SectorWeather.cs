using Content.Server._Starlight.Sectors.Components;
using Content.Server._Starlight.Sectors.Events;
using Content.Server._Starlight.Sectors.Systems;
using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared._Starlight.Singularity.Components;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Singularity.Components;
using Robust.Shared.Map;

// ReSharper disable CheckNamespace
namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleConsoleSystem
{
    [Dependency] private SectorWeatherSystem _sectorWeather = default!;

    [SubscribeLocalEvent]
    private void OnSectorWeatherChanged(SectorWeatherChangedEvent ev) => RefreshShuttleConsoles();

    private NavInterfaceState WithSectorWeather(
        NavInterfaceState state,
        EntityCoordinates? coordinates = null,
        EntityUid? shuttleUid = null)
    {
        var weatherMapId = coordinates is { } weatherCoordinates
            ? _transform.ToMapCoordinates(weatherCoordinates).MapId
            : shuttleUid is { } uid ? Transform(uid).MapID : MapId.Nullspace;
        state.SectorWeatherEvents = _sectorWeather.GetHazardWeatherSnapshot(weatherMapId);
        state.TrackedEntities = coordinates is { } radarCoordinates
            ? GetTrackedEntities(radarCoordinates)
            : new List<NavTrackedEntityState>();
        if (shuttleUid is { } gridUid && TryComp(gridUid, out ShuttleComponent? shuttle))
            state.DampingMode = shuttle.DampingMode;
        return state;
    }

    private List<NavTrackedEntityState> GetTrackedEntities(EntityCoordinates radarCoordinates)
    {
        var tracked = new List<NavTrackedEntityState>();
        var radarMapId = _transform.ToMapCoordinates(radarCoordinates).MapId;
        if (radarMapId == MapId.Nullspace)
            return tracked;

        var query = EntityQueryEnumerator<NavScreenTrackableComponent, TransformComponent, MetaDataComponent>();
        while (query.MoveNext(out var uid, out var marker, out var xform, out var metadata))
        {
            if (xform.MapID != radarMapId)
                continue;

            var label = string.IsNullOrWhiteSpace(marker.Label) ? metadata.EntityName : marker.Label;
            var markerSize = marker.MarkerSize;
            if (TryComp(uid, out SingularityComponent? singularity))
            {
                markerSize += Math.Max(0, singularity.Level - 1) * marker.SingularityLevelSizeGrowth;
            }
            else if (TryComp(uid, out WhiteHoleComponent? whiteHole) &&
                     whiteHole.LinkedSingularity is { } linkedSingularityUid &&
                     TryComp(linkedSingularityUid, out SingularityComponent? linkedSingularity))
            {
                markerSize += Math.Max(0, linkedSingularity.Level - 1) * marker.SingularityLevelSizeGrowth;
            }

            NetCoordinates? spawnCoordinates = null;
            if (marker.TrackerType == NavScreenTrackerType.SpawnTracked &&
                TryComp(uid, out SectorWeatherSpawnedComponent? spawned))
            {
                var spawnMapId = spawned.SpawnMapId == MapId.Nullspace ? xform.MapID : spawned.SpawnMapId;
                if (spawnMapId == radarMapId)
                {
                    var coordinates = _transform.ToCoordinates(
                        _mapSystem.GetMap(radarMapId),
                        new MapCoordinates(spawned.SpawnPosition, spawnMapId));
                    spawnCoordinates = GetNetCoordinates(coordinates);
                }
            }

            tracked.Add(new NavTrackedEntityState(
                GetNetEntity(uid),
                GetNetCoordinates(xform.Coordinates),
                marker.Color,
                label,
                marker.ShowLabel,
                marker.TrackerType,
                spawnCoordinates,
                markerSize));
        }

        return tracked;
    }
}
