using System.Numerics;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleNavControl
{
    public Vector2? WaypointCoords { get; private set; }

    partial void SetWaypoint(Vector2? coordinates)
        => WaypointCoords = coordinates;
}
