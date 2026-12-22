// ReSharper disable CheckNamespace

using Content.Server._Starlight.Shuttles.Systems;
using Content.Server.Shuttles.Components;

namespace Content.Server.Shuttles.Systems;

public sealed partial class EmergencyShuttleSystem
{
    [Dependency] private SectorCoordinateSystem _sectorCoordinates = default!;

    private void AssignCentcommSectorCoordinates()
    {
        var assignedMaps = new HashSet<EntityUid>();
        var query = EntityQueryEnumerator<StationCentcommComponent>();

        while (query.MoveNext(out _, out var centcomm))
        {
            if (centcomm.MapEntity is not { } mapUid || !assignedMaps.Add(mapUid))
                continue;

            _sectorCoordinates.AssignMapAtTravelTime(mapUid, TransitTime, hidden: true);
            _sectorCoordinates.BindCentralCommandCoordinateDisks(mapUid);
        }
    }
}
