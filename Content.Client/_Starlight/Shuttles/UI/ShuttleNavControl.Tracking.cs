using System.Numerics;
using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;
using Robust.Client.Graphics;
using Robust.Shared.Map;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleNavControl
{
    private List<NavTrackedEntityState> _trackedEntities = new();

    private void DrawTrackedEntities(DrawingHandleScreen handle, Matrix3x2 worldToView, MapId mapId)
    {
        foreach (var tracked in _trackedEntities)
        {
            var coordinates = EntManager.GetCoordinates(tracked.Coordinates);
            if (coordinates.EntityId == EntityUid.Invalid)
                continue;

            var mapCoordinates = _transform.ToMapCoordinates(coordinates);
            if (mapCoordinates.MapId != mapId)
                continue;

            var point = Vector2.Transform(mapCoordinates.Position, worldToView);
            var markerColor = Color.ToSrgb(tracked.Color);
            var markerRadius = MathF.Max(2f, tracked.MarkerSize);

            if (tracked.TrackerType == NavScreenTrackerType.SpawnTracked &&
                tracked.SpawnCoordinates is { } spawnCoordinatesNet)
            {
                var spawnCoordinates = EntManager.GetCoordinates(spawnCoordinatesNet);
                if (spawnCoordinates.EntityId != EntityUid.Invalid)
                {
                    var spawnMapCoordinates = _transform.ToMapCoordinates(spawnCoordinates);
                    if (spawnMapCoordinates.MapId == mapId)
                    {
                        var spawnPoint = Vector2.Transform(spawnMapCoordinates.Position, worldToView);
                        DrawDottedLine(handle, spawnPoint, point, markerColor.WithAlpha(0.75f));
                        DrawDottedCircle(handle, spawnPoint, MathF.Max(2.5f, markerRadius * 0.6f), markerColor.WithAlpha(0.85f));
                    }
                }
            }

            var vertices = new[]
            {
                point + new Vector2(0f, -markerRadius),
                point + new Vector2(markerRadius, 0f),
                point + new Vector2(0f, markerRadius),
                point + new Vector2(-markerRadius, 0f),
            };
            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, vertices, markerColor);
            handle.DrawCircle(point, markerRadius + 1f, markerColor.WithAlpha(0.6f), filled: false);

            if (tracked.ShowLabel && !string.IsNullOrWhiteSpace(tracked.Label))
                handle.DrawString(Font, point + new Vector2(6f, -12f), tracked.Label, color: markerColor);
        }
    }

    private static void DrawDottedLine(DrawingHandleScreen handle, Vector2 from, Vector2 to, Color color)
    {
        const float dashLength = 4f;
        const float gapLength = 3f;

        var delta = to - from;
        var totalLength = delta.Length();
        if (totalLength <= float.Epsilon)
            return;

        var direction = delta / totalLength;
        for (var progress = 0f; progress < totalLength; progress += dashLength + gapLength)
        {
            var dashStart = from + direction * progress;
            var dashEnd = from + direction * MathF.Min(progress + dashLength, totalLength);
            handle.DrawLine(dashStart, dashEnd, color);
        }
    }

    private static void DrawDottedCircle(DrawingHandleScreen handle, Vector2 center, float radius, Color color)
    {
        const int segments = 32;
        for (var i = 0; i < segments; i += 2)
        {
            var start = MathF.Tau * i / segments;
            var end = MathF.Tau * (i + 1) / segments;
            var first = center + new Vector2(MathF.Cos(start), MathF.Sin(start)) * radius;
            var second = center + new Vector2(MathF.Cos(end), MathF.Sin(end)) * radius;
            handle.DrawLine(first, second, color);
        }
    }
}
