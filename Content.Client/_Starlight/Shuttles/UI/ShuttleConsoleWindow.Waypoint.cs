using Robust.Shared.Map;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleConsoleWindow
{
    public event Action<MapCoordinates?>? WaypointChanged;

    partial void InitializeWaypoint()
        => MapContainer.OnWaypointChanged += coordinates => WaypointChanged?.Invoke(coordinates);
}
