using Content.Server.GameTicking;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared._Starlight.Station;
using Content.Shared.Roles;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.Systems;
using Content.Shared.Station.Components;
using Content.Shared.StationRecords;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Station;

public sealed partial class StationCrewStatisticsSystem : EntitySystem
{
    [Dependency] private SharedStationRecordsSystem _records = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private EmergencyShuttleSystem _emergency = default!;

    private readonly HashSet<MapId> _stationMaps = new();

    public override void Initialize()
        => SubscribeLocalEvent<GameRunLevelChangedEvent>(OnRoundEnd);

    private void OnRoundEnd(GameRunLevelChangedEvent ev)
    {
        if (ev.New != GameRunLevel.PostRound)
            return;

        var query = EntityQueryEnumerator<StationCrewStatisticsComponent>();

        while (query.MoveNext(out var station, out var comp))
        {
            CheckStation((station, comp));
        }
    }

    private void CheckStation(Entity<StationCrewStatisticsComponent> station, StationRecordsComponent? records = null)
    {
        if (!Resolve(station, ref records, false))
            return;

        station.Comp.Clear();
        CollectStationMaps(station);

        foreach (var (id, record) in _records.GetRecordsOfType<GeneralStationRecord>(station, records))
        {
            if (!_proto.TryIndex<JobPrototype>(record.JobPrototype, out var job))
                continue;

            if (job.ID == "StationAi")
                continue;

            var isBorg = job.ID == "Borg";

            if (isBorg)
                station.Comp.Borgs++;
            else
                station.Comp.Crew++;

            if (record.Entity is null || !TryGetEntity(record.Entity.Value, out var ent) || TerminatingOrDeleted(ent))
            {
                if (isBorg)
                    station.Comp.LostBorgs++;
                else
                    station.Comp.LostCrew++;
                continue;
            }

            if (!IsEvacuated(ent.Value))
                continue;

            if (isBorg)
                station.Comp.StolenBorgs++;
            else
                station.Comp.EvacuatedCrew++;
        }
    }

    private void CollectStationMaps(EntityUid station)
    {
        _stationMaps.Clear();

        if (!TryComp<StationDataComponent>(station, out var data))
            return;

        var grids = data.MainGrids.Count > 0 ? data.MainGrids : data.Grids;
        foreach (var grid in grids)
        {
            if (Exists(grid))
                _stationMaps.Add(Transform(grid).MapID);
        }
    }

    private bool IsEvacuated(EntityUid ent)
    {
        var xform = Transform(ent);

        if (xform.MapID == MapId.Nullspace)
            return false;

        if (xform.GridUid is { } grid)
        {
            if (_emergency.ShuttlesLeft && HasComp<EmergencyShuttleComponent>(grid))
                return true;

            if (TryComp<FTLComponent>(grid, out var ftl) && ftl.State == FTLState.Starting)
                return true;
        }

        return _stationMaps.Count > 0 && !_stationMaps.Contains(xform.MapID);
    }
}
