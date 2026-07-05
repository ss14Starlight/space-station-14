using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleMapControl
{
    public Vector2? WaypointCoords { get; set; }

    private void DrawWaypoint(DrawingHandleScreen handle, Matrix3x2 worldToView, TimeSpan realTime)
    {
        if (WaypointCoords is not { } waypoint ||
            _shuttleEntity is not { } shuttleEntity ||
            !EntManager.TryGetComponent(shuttleEntity, out TransformComponent? shuttleXform) ||
            shuttleXform.MapID == MapId.Nullspace)
        {
            return;
        }

        var (gridPos, gridRot) = _xformSystem.GetWorldPositionRotation(shuttleXform);
        gridPos = Maps.GetGridPosition(shuttleEntity, gridPos, gridRot);

        var screenGridPos = Vector2.Transform(gridPos, worldToView);
        var screenWaypoint = Vector2.Transform(waypoint, worldToView);

        handle.DrawDottedLine(screenGridPos, screenWaypoint, Color.White, (float)realTime.TotalSeconds * 30f);
        handle.DrawCircle(screenWaypoint, 10f, Color.White, false);
    }
}
