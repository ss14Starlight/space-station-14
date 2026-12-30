using Robust.Shared.Map;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleNavControl
{
    public MapCoordinates? WaypointCoords { get; private set; }

    partial void SetWaypoint(MapCoordinates? coordinates)
        => WaypointCoords = coordinates;
}
