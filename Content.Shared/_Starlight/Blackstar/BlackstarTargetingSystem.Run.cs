using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.Shared._Starlight.Blackstar;

public sealed partial class BlackstarTargetingSystem
{
    public static float RunLength(BlackstarRunComponent run) => (run.Count - 1) * run.Spacing;

    // Keep the same clearance beyond the first and last bombs as along the sides.
    public static float FootprintLength(BlackstarRunComponent run)
        => RunLength(run) + Math.Max(run.Spacing, run.Width - 2 * run.Stagger);

    public static Vector2 RunOffset(BlackstarRunComponent run, Vector2 heading, int index)
        => heading * (index * run.Spacing - RunLength(run) / 2);

    public static Vector2 BombOffset(BlackstarRunComponent run, Vector2 heading, int index)
        => RunOffset(run, heading, index) + new Vector2(-heading.Y, heading.X) * (index % 2 == 0 ? run.Stagger : -run.Stagger);

    public static TimeSpan RunDelay(BlackstarAirstrikeComponent flight, BlackstarRunComponent run, int index)
        => TimeSpan.FromSeconds(index * run.Spacing / flight.Speed);

    public static TimeSpan RunOverhead(BlackstarAirstrikeComponent flight, BlackstarRunComponent run)
        => OverheadTime(flight) + RunDelay(flight, run, run.Count - 1) / 2;

    public static TimeSpan BombFallTime(BlackstarAirstrikeComponent flight, BlackstarRunComponent run, int index)
        => flight.FallTime + RunDelay(flight, run, index % 2);

    public static (Vector2 Offset, Vector2 Shadow) RunBombPath(BlackstarAirstrikeComponent flight,
        BlackstarRunComponent run, int index, Vector2 impact, float progress)
    {
        var heading = flight.Heading;
        var rack = BombOffset(run, heading, index) - heading * (flight.ReleaseDistance + index % 2 * run.Spacing);
        var distance = Vector2.Dot(impact - rack, heading);
        var duration = (float) BombFallTime(flight, run, index).TotalSeconds;
        var forward = heading * MathF.Min(flight.Speed * duration, distance * 0.75f);

        var fall = progress * progress;
        var offset = Vector2.Lerp(rack, impact, fall) + forward * (progress * (1 - progress));
        var shadow = impact - heading * (run.Spacing * 0.6f * (1 - fall));
        return (offset, shadow);
    }

    public string? GetHeadingError(EntityUid user, MapCoordinates center, MapCoordinates pointer, out Vector2 heading)
    {
        heading = default;
        var xform = Transform(user);
        if (xform.MapUid is not { } planet || pointer.MapId != center.MapId
            || xform.MapID != center.MapId || !_gridQuery.TryComp(planet, out var grid))
            return "blackstar-radio-planet";

        var distanceSquared = Vector2.DistanceSquared(pointer.Position, center.Position);
        if (!float.IsFinite(distanceSquared) || distanceSquared > 64 * 64)
            return "blackstar-radio-range";

        var tile = _map.GetTileRef(planet, grid, pointer);
        if (!IsSurface(planet, tile, pointer))
            return "blackstar-radio-surface";

        var axis = _map.GridTileToWorld(planet, grid, tile.GridIndices).Position - center.Position;
        if (axis.LengthSquared() < 0.01f)
            return "blackstar-run-direction";

        heading = Vector2.Normalize(axis);
        return null;
    }

    public bool ValidRun(EntityUid planet, MapCoordinates center, Vector2 heading, BlackstarRunComponent run)
    {
        if (run.Count is < 2 or > 64 || run.Width is < 1 or > 12 || run.Spacing is <= 0 or > 8
            || FootprintLength(run) > 64 || run.Stagger < 0 || run.Stagger > run.Width / 2
            || !_biomeQuery.HasComp(planet) || !_gridQuery.TryComp(planet, out var grid))
            return false;

        var side = new Vector2(-heading.Y, heading.X);
        // Check tile centers in the rotated rectangle, including partially crossed tiles
        // on diagonal passes. Sampling only the centerline can miss a gap in either edge.
        var half = FootprintLength(run) / 2;
        var width = run.Width / 2;
        var bounds = (Vector2.Abs(heading) * half + Vector2.Abs(side) * width).Ceiled();
        var margin = (MathF.Abs(heading.X) + MathF.Abs(heading.Y)) / 2;
        for (var i = -bounds.X; i <= bounds.X; i++)
        for (var j = -bounds.Y; j <= bounds.Y; j++)
        {
            var delta = new Vector2(i, j);
            if (MathF.Abs(Vector2.Dot(delta, heading)) >= half + margin
                || MathF.Abs(Vector2.Dot(delta, side)) >= width + margin)
                continue;

            var point = new MapCoordinates(center.Position + delta, center.MapId);
            if (!IsSurface(planet, _map.GetTileRef(planet, grid, point), point))
                return false;
        }

        return true;
    }
}
