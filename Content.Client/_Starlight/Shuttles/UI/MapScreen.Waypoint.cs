using System.Numerics;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.UI;

public sealed partial class MapScreen
{
    private bool _waypointInputEditing;
    private bool _updatingWaypointText;
    private bool _waypointPendingSync;
    private Vector2? _pendingWaypoint;

    public event Action<Vector2?>? OnWaypointChanged;

    partial void InitializeWaypoint()
    {
        WaypointCoordsX.OnTextChanged += _ =>
        {
            if (!_updatingWaypointText)
                _waypointInputEditing = true;
        };
        WaypointCoordsY.OnTextChanged += _ =>
        {
            if (!_updatingWaypointText)
                _waypointInputEditing = true;
        };
        WaypointCoordsX.OnTextEntered += _ => UpdateWaypointEdits();
        WaypointCoordsY.OnTextEntered += _ => UpdateWaypointEdits();
        WaypointButton.OnPressed += _ => SetWaypoint(null);
        UpdateWaypointDisplay();
    }

    partial void SetWaypoint(Vector2? coordinates)
    {
        if (MapRadar.WaypointCoords == coordinates)
        {
            _waypointInputEditing = false;
            UpdateWaypointDisplay();
            return;
        }

        MapRadar.WaypointCoords = coordinates;
        _waypointInputEditing = false;
        _waypointPendingSync = true;
        _pendingWaypoint = coordinates;
        UpdateWaypointDisplay();
        OnWaypointChanged?.Invoke(coordinates);
    }

    partial void UpdateWaypointFromState(Vector2? coordinates)
    {
        if (_waypointPendingSync)
        {
            if (_pendingWaypoint != coordinates)
                return;

            _waypointPendingSync = false;
        }

        MapRadar.WaypointCoords = coordinates;
        if (!_waypointInputEditing)
            UpdateWaypointDisplay();
    }

    partial void UpdateWaypointDisplay()
    {
        _updatingWaypointText = true;
        if (MapRadar.WaypointCoords is { } coordinates)
        {
            WaypointCoordsX.Text = coordinates.X.ToString("0.0");
            WaypointCoordsY.Text = coordinates.Y.ToString("0.0");
            WaypointButton.Disabled = false;
        }
        else
        {
            WaypointCoordsX.Text = string.Empty;
            WaypointCoordsY.Text = string.Empty;
            WaypointButton.Disabled = true;
        }

        WaypointButton.Text = Loc.GetString("shuttle-console-waypoint-clear");
        _updatingWaypointText = false;
    }

    private void UpdateWaypointEdits()
    {
        var current = MapRadar.WaypointCoords ?? Vector2.Zero;
        var x = float.TryParse(WaypointCoordsX.Text, out var xValue) && float.IsFinite(xValue)
            ? xValue
            : current.X;
        var y = float.TryParse(WaypointCoordsY.Text, out var yValue) && float.IsFinite(yValue)
            ? yValue
            : current.Y;
        SetWaypoint(new Vector2(x, y));
    }
}
