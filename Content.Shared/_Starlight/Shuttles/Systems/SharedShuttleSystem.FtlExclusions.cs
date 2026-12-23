// ReSharper disable CheckNamespace

using Content.Shared.Shuttles.UI.MapObjects;
using Robust.Shared.Map;

namespace Content.Shared.Shuttles.Systems;

public abstract partial class SharedShuttleSystem
{
    public bool FTLExclusionFree(
        EntityCoordinates coordinates,
        List<ShuttleExclusionObject>? exclusionZones) =>
        coordinates.IsValid(EntityManager) && FTLExclusionFree(XformSystem.ToMapCoordinates(coordinates), exclusionZones);

    private bool FTLExclusionFree(
        MapCoordinates coordinates,
        List<ShuttleExclusionObject>? exclusionZones)
    {
        if (exclusionZones == null)
            return true;

        foreach (var exclusion in exclusionZones)
        {
            var exclusionCoordinates = XformSystem.ToMapCoordinates(GetCoordinates(exclusion.Coordinates));
            if (exclusionCoordinates.MapId != coordinates.MapId)
                continue;

            if ((coordinates.Position - exclusionCoordinates.Position).Length() <= exclusion.Range)
                return false;
        }

        return true;
    }
}
