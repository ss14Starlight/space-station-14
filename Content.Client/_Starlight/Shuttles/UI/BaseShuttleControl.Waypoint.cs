using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.UI;

public partial class BaseShuttleControl
{
    [Dependency] private IGameTiming _waypointTiming = default!;
    private SharedTransformSystem _waypointTransform = default!;

    partial void InitializeWaypoint()
        => _waypointTransform = EntManager.System<SharedTransformSystem>();

    protected void DrawWaypoint(
        DrawingHandleScreen handle,
        Matrix3x2 worldToView,
        MapCoordinates? waypointCoords,
        EntityUid? shuttle,
        MapId viewingMap)
    {
        if (waypointCoords is not { } waypoint ||
            waypoint.MapId != viewingMap)
        {
            return;
        }

        var screenWaypoint = Vector2.Transform(waypoint.Position, worldToView);
        if (shuttle is { } shuttleUid &&
            EntManager.TryGetComponent(shuttleUid, out TransformComponent? shuttleXform) &&
            shuttleXform.MapID == waypoint.MapId)
        {
            var (gridPos, gridRot) = _waypointTransform.GetWorldPositionRotation(shuttleXform);
            gridPos = Maps.GetGridPosition(shuttleUid, gridPos, gridRot);
            gridPos = Vector2.Transform(gridPos, worldToView);
            handle.DrawDottedLine(gridPos, screenWaypoint, Color.White, (float)_waypointTiming.RealTime.TotalSeconds * 30f);
        }

        handle.DrawCircle(screenWaypoint, 10f, Color.White, false);
    }
}
