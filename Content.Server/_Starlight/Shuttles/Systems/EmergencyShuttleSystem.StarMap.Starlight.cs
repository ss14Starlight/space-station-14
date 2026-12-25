// ReSharper disable CheckNamespace

using Content.Server._Starlight.Shuttles.Systems;
using Content.Server.Shuttles.Components;

namespace Content.Server.Shuttles.Systems;

public sealed partial class EmergencyShuttleSystem
{
    [Dependency] private StarMapCoordinateSystem _starMapCoordinates = default!;

    private void AssignCentcommStarMapCoordinates()
    {
        var assignedMaps = new HashSet<EntityUid>();
        var query = EntityQueryEnumerator<StationCentcommComponent>();

        while (query.MoveNext(out _, out var centcomm))
        {
            if (centcomm.MapEntity is not { } mapUid || !assignedMaps.Add(mapUid))
                continue;

            _starMapCoordinates.AssignMapAtTravelTime(mapUid, TransitTime, hidden: true);
            _starMapCoordinates.BindCentralCommandCoordinateDisks(mapUid);
        }
    }
}
