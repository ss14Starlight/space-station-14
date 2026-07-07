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
        WaypointCoordsX.OnTextEntered += args => SetWaypointFromText(args.Text, true);
        WaypointCoordsY.OnTextEntered += args => SetWaypointFromText(args.Text, false);
        WaypointButton.OnPressed += _ => SetWaypoint(null);
        UpdateWaypointDisplay();
    }

    partial void SetWaypoint(Vector2? coordinates)
    {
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

    private void SetWaypointFromText(string text, bool updateX)
    {
        if (!float.TryParse(text, out var value) || !float.IsFinite(value))
            return;

        var current = MapRadar.WaypointCoords ?? Vector2.Zero;
        var otherText = updateX ? WaypointCoordsY.Text : WaypointCoordsX.Text;
        var otherValue = updateX ? current.Y : current.X;
        if (!string.IsNullOrWhiteSpace(otherText) &&
            (!float.TryParse(otherText, out otherValue) || !float.IsFinite(otherValue)))
        {
            return;
        }

        var coordinates = updateX
            ? new Vector2(value, otherValue)
            : new Vector2(otherValue, value);
        SetWaypoint(coordinates);
    }
}
