using System.Numerics;
using Content.Client.Resources;
using Content.Shared._Starlight.Blackstar;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Enums;
using Robust.Shared.Map;

namespace Content.Client._Starlight.Blackstar;

public sealed partial class BlackstarAirstrikeOverlay : Robust.Client.Graphics.Overlay
{
    private readonly BlackstarAirstrikeSystem _system;
    private readonly SpriteSystem _sprite;
    private readonly IEyeManager _eye;
    private readonly Font _font;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities | OverlaySpace.WorldSpaceBelowFOV | OverlaySpace.ScreenSpace;

    public BlackstarAirstrikeOverlay(BlackstarAirstrikeSystem system, IResourceCache cache, SpriteSystem sprite, IEyeManager eye)
    {
        _system = system;
        _sprite = sprite;
        _eye = eye;
        _font = cache.GetFont("/Fonts/NotoSans/NotoSans-Bold.ttf", 11);
        ZIndex = (int) Content.Shared.DrawDepth.DrawDepth.HighFloorObjects;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (args.Space is OverlaySpace.WorldSpaceBelowFOV or OverlaySpace.WorldSpaceEntities)
        {
            var ground = args.Space == OverlaySpace.WorldSpaceEntities;
            foreach (var flight in _system.Flights)
            {
                if (flight.Point.MapId != args.MapId)
                    continue;

                if (!ground && flight.ShowPlane)
                    DrawAircraftShadow(args.WorldHandle, flight);

                if (!flight.ShowBombs)
                    continue;

                if (flight.Run is { } run)
                    DrawRun(args.WorldHandle, flight, run, ground);
                else if (ground && flight.Profile.VisibleFallTime > TimeSpan.Zero)
                    DrawBomb(args.WorldHandle, flight, flight.Fall, flight.BombOffset, shadow: true);
                else if (ground)
                    DrawBombShadow(args.WorldHandle, flight.Point.Position, flight.Profile.ShadowRadius, flight.Fall);
                else if (VisibleBomb(flight.Profile, flight.Remaining, flight.BombOffset) is { } bomb)
                    DrawBomb(args.WorldHandle, flight, bomb.Progress, bomb.Offset);
            }

            if (!ground)
                return;
        }

        if (_system.Reticle is not { } preview || preview.Mark.MapId != args.MapId)
            return;

        if (args.Space == OverlaySpace.ScreenSpace)
        {
            var handle = args.ScreenHandle;
            var size = handle.GetDimensions(_font, preview.Label, 1f);
            var position = _eye.WorldToScreen(preview.Mark.Position) + new Vector2(-size.X / 2, 28);
            var bounds = args.ViewportBounds;
            position.X = Math.Clamp(position.X, bounds.Left + 6, Math.Max(bounds.Left + 6, bounds.Right - 6 - size.X));
            position.Y = Math.Clamp(position.Y, bounds.Top + 5, Math.Max(bounds.Top + 5, bounds.Bottom - size.Y - 5));
            handle.DrawRect(new UIBox2(position - new Vector2(5, 3), position + size + new Vector2(5, 3)),
                Color.Black.WithAlpha(0.82f));
            handle.DrawString(_font, position, preview.Label, preview.Target == null ? Color.Salmon : Color.White);
            return;
        }

        var world = args.WorldHandle;
        var mark = preview.Mark.Position;
        if (preview.Target is not { } target)
        {
            world.DrawLine(mark - new Vector2(0.3f), mark + new Vector2(0.3f), Color.Red);
            world.DrawLine(mark - new Vector2(0.3f, -0.3f), mark + new Vector2(0.3f, -0.3f), Color.Red);
            return;
        }

        var impact = target.Impact.Position;
        if (preview.Run is { } corridor)
        {
            DrawCorridor(world, target.Mark.Position, target.Heading, corridor);
            return;
        }

        var tint = Color.OrangeRed;
        world.DrawCircle(impact, preview.Radius, tint.WithAlpha(0.12f));
        world.DrawCircle(impact, preview.Radius, tint, false);
        world.DrawCircle(mark, 0.4f, Color.White, false);
        world.DrawCircle(impact, 0.12f, tint);
        var tip = impact - target.Heading * 0.6f;
        var side = new Vector2(-target.Heading.Y, target.Heading.X) * 0.25f;
        world.DrawLine(impact - target.Heading * 2.5f, tip, Color.White);
        world.DrawLine(tip, tip - target.Heading * 0.4f + side, Color.White);
        world.DrawLine(tip, tip - target.Heading * 0.4f - side, Color.White);
    }

    internal static (float Progress, Vector2 Offset)? VisibleBomb(BlackstarAirstrikeComponent strike,
        float remaining, Vector2 groundOffset)
    {
        var duration = (float) strike.VisibleFallTime.TotalSeconds;
        if (duration <= 0)
            return (1 - remaining / (float) strike.FallTime.TotalSeconds, groundOffset);
        if (remaining > duration)
            return null;

        // Project height back along the approach so the bomb accelerates into its moving shadow.
        var progress = 1 - remaining / duration;
        var height = (1 - progress) * (1 + 0.65f * progress);
        var offset = groundOffset - strike.Heading * (strike.ReleaseDistance * 2 / 3 * height);
        return (progress, offset);
    }

    private void DrawBomb(DrawingHandleWorld handle, BlackstarAirstrikeSystem.Flight flight,
        float progress, Vector2 offset, bool shadow = false)
    {
        if (flight.Profile.Bomb is not { } ordnance)
            return;

        var bomb = _sprite.Frame0(ordnance);
        var size = bomb.Size * (flight.Profile.BombScale / EyeManager.PixelsPerMeter);
        // Track the center at release and the fuse at contact.
        var weight = progress * progress;
        if (flight.Run == null)
            weight *= 3 - 2 * progress;
        var axis = flight.Profile.Heading;
        var position = flight.Point.Position + offset - axis * (size.X * 0.44f * weight);
        var tint = Color.White;
        if (flight.Profile.VisibleFallTime > TimeSpan.Zero)
        {
            if (!_system.OpenSky(flight.Grid, flight.Roofs, new MapCoordinates(position, flight.Point.MapId)))
                return;

            if (shadow)
            {
                size *= 1 + 0.4f * (1 - weight);
                tint = Color.Black.WithAlpha(0.16f + 0.62f * progress * progress);
            }
            else
                tint = Color.White.WithAlpha(Math.Min(1, progress * 8));
        }

        if (flight.Run != null)
        {
            var tail = position - axis * (size.X * 0.42f);
            var fin = new Vector2(-axis.Y, axis.X) * (size.Y * 0.12f);
            var wake = axis * (1.35f * progress);
            var wakeTint = Color.White.WithAlpha(0.36f * MathF.Sin(MathF.PI * progress));
            handle.DrawLine(tail + fin, tail + fin - wake, wakeTint);
            handle.DrawLine(tail - fin, tail - fin - wake * 0.75f, wakeTint);
        }

        var bounds = Box2.CenteredAround(position, size);
        handle.DrawTextureRect(bomb, new Box2Rotated(bounds, axis.ToAngle(), position), tint);
    }

    private static void DrawBombShadow(DrawingHandleWorld handle, Vector2 center, float radius, float progress)
    {
        var height = 1 - progress * progress;
        handle.DrawCircle(center, radius * (1 + 1.6f * height), Color.Black.WithAlpha(0.16f + 0.65f * progress));
    }
}
