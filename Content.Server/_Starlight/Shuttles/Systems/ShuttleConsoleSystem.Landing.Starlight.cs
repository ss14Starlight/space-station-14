// ReSharper disable CheckNamespace

using Content.Shared.Shuttles.UI.MapObjects;
using Robust.Shared.Map;

namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleConsoleSystem
{
    internal bool IsFTLFree(
        EntityUid shuttleUid,
        EntityCoordinates coordinates,
        Angle angle,
        bool checkRange = true)
    {
        List<ShuttleExclusionObject>? exclusions = null;
        GetExclusions(ref exclusions);
        return _shuttle.FTLFree(shuttleUid, coordinates, angle, exclusions, checkRange);
    }

    internal bool IsFTLExclusionFree(EntityCoordinates coordinates)
    {
        List<ShuttleExclusionObject>? exclusions = null;
        GetExclusions(ref exclusions);
        return _shuttle.FTLExclusionFree(coordinates, exclusions);
    }
}
