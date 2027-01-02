using System.Numerics;
using Content.Shared._Starlight.Blackstar;
using Robust.Client.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Utility;

namespace Content.Client._Starlight.Blackstar;

public sealed partial class BlackstarAirstrikeOverlay
{
    private readonly SpriteSpecifier _bombShadow = new SpriteSpecifier.Rsi(
        new ResPath("_Starlight/Admeme/Scarlet/blackstar_support/carpet.rsi"), "shadow");

    private static void DrawCorridor(DrawingHandleWorld handle, Vector2 center, Vector2 heading, BlackstarRunComponent run)
    {
        var length = BlackstarTargetingSystem.FootprintLength(run);
        var bounds = Box2.CenteredAround(center, new Vector2(length, run.Width));
        var rotated = new Box2Rotated(bounds, heading.ToAngle(), center);
        handle.DrawRect(rotated, Color.OrangeRed.WithAlpha(0.13f));
        handle.DrawRect(rotated, Color.OrangeRed, false);
        handle.DrawCircle(center, 0.36f, Color.White, false);
        for (var i = -2; i <= 2; i++)
        {
            var tip = center + heading * (length / 5 * i + 1.5f);
            handle.DrawLine(tip - heading, tip, Color.White);
            DrawArrow(handle, tip, heading, Color.White);
            DrawArrow(handle, tip + heading * 0.26f, heading, Color.Yellow);
        }

        for (var i = 0; i < run.Count; i++)
            handle.DrawCircle(center + BlackstarTargetingSystem.BombOffset(run, heading, i), 0.22f, Color.Orange);
    }

    private static void DrawArrow(DrawingHandleWorld handle, Vector2 tip, Vector2 heading, Color color)
    {
        var wing = new Vector2(-heading.Y, heading.X) * 0.32f;
        handle.DrawLine(tip, tip - heading * 0.55f + wing, color);
        handle.DrawLine(tip, tip - heading * 0.55f - wing, color);
    }

    private void DrawRun(DrawingHandleWorld handle, BlackstarAirstrikeSystem.Flight flight, BlackstarRunComponent run, bool ground)
    {
        var profile = flight.Profile;
        for (var i = 0; i < run.Count; i++)
        {
            if (run.BombOffsets?[i] is not { } offset)
                continue;

            var until = flight.Remaining + (float) BlackstarTargetingSystem.RunDelay(profile, run, i).TotalSeconds;
            var span = (float) BlackstarTargetingSystem.BombFallTime(profile, run, i).TotalSeconds;
            if (until <= 0 || until > span)
                continue;

            var impact = new MapCoordinates(flight.Point.Position + offset, flight.Point.MapId);
            if (ground && !_system.OpenSky(flight.Grid, flight.Roofs, impact))
                continue;

            var progress = 1 - until / span;
            var path = BlackstarTargetingSystem.RunBombPath(profile, run, i, offset, progress);
            var position = flight.Point.Position + (ground ? path.Shadow : path.Offset);
            if (!_system.OpenSky(flight.Grid, flight.Roofs, new MapCoordinates(position, flight.Point.MapId)))
                continue;

            if (!ground)
            {
                DrawBomb(handle, flight, progress, path.Offset);
                continue;
            }

            var height = 1 - progress * progress;
            var radius = profile.ShadowRadius * (1.25f + 1.65f * height);
            var bounds = Box2.CenteredAround(position, new Vector2(2.4f, 1.2f) * radius);
            handle.DrawTextureRect(_sprite.Frame0(_bombShadow), bounds, Color.Black.WithAlpha(0.82f - 0.55f * height));
        }
    }
}
