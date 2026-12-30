using System.Numerics;
using Content.Shared._Starlight.Blackstar;
using Content.Shared.Light.Components;
using Robust.Client.Graphics;
using Robust.Shared.Map;

namespace Content.Client._Starlight.Blackstar;

public sealed partial class BlackstarAirstrikeOverlay
{
    private readonly Dictionary<Vector2i, bool> _sky = new();

    // Draw after entities, before FOV. The shadow sweeps over people and props while
    // the falling object remains above it. All parts share the moving audio source's center.
    private void DrawAircraftShadow(DrawingHandleWorld handle, BlackstarAirstrikeSystem.Flight flight)
    {
        var profile = flight.Profile;
        var crossing = flight.Run is { } run
            ? BlackstarTargetingSystem.RunOverhead(profile, run)
            : BlackstarTargetingSystem.OverheadTime(profile);
        var overhead = (float) (profile.ImpactTime - crossing).TotalSeconds;
        var pass = overhead - flight.Remaining;
        var edge = Math.Min(pass + (float) profile.ApproachTime.TotalSeconds, (float) profile.DepartureTime.TotalSeconds - pass);
        var opacity = profile.ShadowOpacity * Math.Clamp(edge * 3, 0, 1);

        _sky.Clear();
        ProjectShadow(handle, flight, _sprite.Frame0(profile.Aircraft), flight.Plane, profile.Heading.ToAngle(), opacity);
    }

    private void ProjectShadow(DrawingHandleWorld handle, BlackstarAirstrikeSystem.Flight flight,
        Texture texture, Vector2 center, Angle rotation, float opacity)
    {
        var scale = flight.Profile.AircraftScale / EyeManager.PixelsPerMeter;
        var size = texture.Size * scale;
        var bounds = Box2.CenteredAround(center, size);
        var tint = Color.Black.WithAlpha(opacity);
        if (!NearRoof(flight.Roofs, center, size.Length() / 2))
        {
            if (_system.OpenSky(flight.Grid, flight.Roofs, new MapCoordinates(center, flight.Point.MapId)))
                handle.DrawTextureRect(texture, new Box2Rotated(bounds, rotation, center), tint);
            return;
        }

        // Near a roof, draw only contiguous outdoor sections of each strip. A single
        // center check would blink the entire aircraft out as it crossed a building.
        const int step = 16;
        var axis = rotation.RotateVec(Vector2.UnitX);
        var down = new Vector2(axis.Y, -axis.X);
        var topLeft = center - (axis * size.X + down * size.Y) / 2;
        for (var y = 0; y < texture.Height; y += step)
        {
            var start = -1;
            for (var x = 0; x <= texture.Width; x += step)
            {
                if (x < texture.Width)
                {
                    var sample = topLeft + (axis * (x + step / 2) + down * (y + step / 2)) * scale;
                    var tile = new Vector2i((int) MathF.Floor(sample.X), (int) MathF.Floor(sample.Y));
                    if (!_sky.TryGetValue(tile, out var clear))
                    {
                        clear = _system.OpenSky(flight.Grid, flight.Roofs, new MapCoordinates(sample, flight.Point.MapId));
                        _sky.Add(tile, clear);
                    }

                    if (clear)
                    {
                        if (start < 0)
                            start = x;
                        continue;
                    }
                }

                if (start < 0)
                    continue;

                var rect = new Box2(bounds.Left + start * scale, bounds.Top - (y + step) * scale,
                    bounds.Left + x * scale, bounds.Top - y * scale);
                handle.DrawTextureRectRegion(texture, new Box2Rotated(rect, rotation, center), tint,
                    new UIBox2(start, y, x, y + step));
                start = -1;
            }
        }
    }

    private static bool NearRoof(RoofComponent? roofs, Vector2 center, float radius)
    {
        if (roofs == null || roofs.Data.Count == 0)
            return false;

        // Flight markers only exist on the planet's own grid.
        var first = SharedMapSystem.GetChunkIndices(center - new Vector2(radius), RoofComponent.ChunkSize);
        var last = SharedMapSystem.GetChunkIndices(center + new Vector2(radius), RoofComponent.ChunkSize);
        for (var x = first.X; x <= last.X; x++)
        for (var y = first.Y; y <= last.Y; y++)
        {
            if (roofs.Data.ContainsKey(new Vector2i(x, y)))
                return true;
        }

        return false;
    }
}
