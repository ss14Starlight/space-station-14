using System.Numerics;
using Robust.Shared.Serialization;

// ReSharper disable CheckNamespace
namespace Content.Shared.Shuttles.Events;

/// <summary>
/// Sets or clears a shuttle console waypoint.
/// </summary>
[Serializable, NetSerializable]
public sealed class ShuttleConsoleWaypointMessage : BoundUserInterfaceMessage
{
    public Vector2? Coords;
}
