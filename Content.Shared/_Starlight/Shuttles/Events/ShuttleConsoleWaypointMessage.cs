using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Shuttles.Events;

/// <summary>
/// Sets or clears a shuttle console waypoint.
/// </summary>
[Serializable, NetSerializable]
public sealed class ShuttleConsoleWaypointMessage : BoundUserInterfaceMessage
{
    public MapCoordinates? Coords;
}
