using System.Numerics;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.UI;

public sealed partial class MapScreen
{
    public event Action<Vector2?>? OnWaypointChanged;

    partial void InitializeWaypoint()
        => WaypointButton.OnPressed += _ => SetWaypoint(null);

    partial void SetWaypoint(Vector2? coordinates)
    {
        MapRadar.WaypointCoords = coordinates;
        OnWaypointChanged?.Invoke(coordinates);
    }

    partial void UpdateWaypointDisplay()
    {
        if (MapRadar.WaypointCoords is not { } coordinates)
        {
            WaypointCoords.Text = Loc.GetString("shuttle-console-waypoint-not-set");
            WaypointButton.Text = Loc.GetString("shuttle-console-waypoint-place");
            return;
        }

        WaypointCoords.Text = Loc.GetString("shuttle-console-position-value",
            ("X", $"{coordinates.X:0.0}"),
            ("Y", $"{coordinates.Y:0.0}"));
        WaypointButton.Text = Loc.GetString("shuttle-console-waypoint-clear");
    }
}
