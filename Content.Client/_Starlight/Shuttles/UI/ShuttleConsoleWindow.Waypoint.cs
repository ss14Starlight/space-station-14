using System.Numerics;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleConsoleWindow
{
    public event Action<Vector2?>? WaypointChanged;

    partial void InitializeWaypoint()
        => MapContainer.OnWaypointChanged += coordinates => WaypointChanged?.Invoke(coordinates);
}
