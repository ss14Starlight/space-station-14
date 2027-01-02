using System.Numerics;
using Content.Shared._Starlight.TacticalVisor;
using Robust.Client.Graphics;

namespace Content.Client._Starlight.TacticalVisor;

public sealed partial class TacticalVisorOverlay
{
    private const float RowHeight = 22f;
    private const float MinSquadWidth = 226f;
    private const float MaxSquadWidth = 328f;
    private const float BadgeInset = 31f;
    private const float ColumnGap = 6f;
    private const float NameGap = 8f;
    private const float RangeInset = 10f;
    // Leave one action button's width along the left edge.
    private const float SquadLeftInset = 52f;
    private readonly string _connecting = Loc.GetString("tactical-visor-squad-connecting");
    private readonly string _interference = Loc.GetString("tactical-visor-jammed");
    private readonly string _awaitingMembers = Loc.GetString("tactical-visor-awaiting-members");
    private readonly string _rangeSample = Loc.GetString("tactical-visor-squad-range", ("meters", 999));
    private readonly string _hurt = Loc.GetString("tactical-visor-squad-triage", ("condition", nameof(TacticalVisorCondition.Hurt)));
    private readonly string _critical = Loc.GetString("tactical-visor-squad-triage", ("condition", nameof(TacticalVisorCondition.Critical)));
    private readonly string _dead = Loc.GetString("tactical-visor-squad-triage", ("condition", nameof(TacticalVisorCondition.Dead)));
    private TacticalVisorMarker[] _markers = [];
    private string[] _designations = [];
    private TacticalVisorSquadRow[]? _measuredRows;
    private float _measuredScale;
    private (float NameOffset, float Width) _squadLayout;

    private void DrawSquad(in OverlayDrawArgs args, UIBox2 instruments, float uiScale, Color tint)
    {
        if (_readout.SquadHeader is not { } header || args.ViewportControl == null)
            return;

        var rows = _readout.Squad;
        var panel = GetSquadPanelBounds(args.ViewportBounds, uiScale, rows.Length, out var scale);
        if (scale <= 0)
            return;

        var screen = args.ScreenHandle;
        if (_measuredRows != rows || _measuredScale != scale)
        {
            _squadLayout = MeasureSquad(screen, rows, scale);
            _measuredRows = rows;
            _measuredScale = scale;
        }

        var right = panel.Bottom <= instruments.Top ? args.ViewportBounds.Right : instruments.Left;
        panel.Right = MathF.Max(panel.Right, MathF.Min(panel.Left + _squadLayout.Width, right - (PanelMargin * scale)));
        if (Visor.Comp.UsesFireteams)
            panel = _hud.Squad.Place(args.ViewportBounds, panel, scale);

        var origin = _hud.GetWearerPosition(Wearer);
        var projection = args.ViewportControl.GetWorldToScreenMatrix();
        UIBox2 bounds = args.ViewportBounds;
        if (!_readout.Jammed && origin.MapId == args.MapId)
        {
            var headHeight = Vector2.TransformNormal(Vector2.UnitY, projection).Length() * 0.55f;
            if (Visor.Comp.UsesFireteams)
                DrawOtherSquads(args, projection, bounds, headHeight, scale);

            foreach (var row in rows)
            {
                if (_hud.ResolvePosition(row.Contact) is not { } fix || fix.MapId != args.MapId)
                    continue;

                var target = Vector2.Transform(fix.Position, projection);
                if (bounds.Contains(target))
                {
                    _hud.DrawTeammateOutline(Wearer, Visor.Owner, args, row.Contact, target, projection);
                    DrawNameMarker(screen, target, headHeight, bounds, row, scale);
                }
            }
        }

        screen.DrawRect(panel, PanelBackground);
        screen.DrawRect(UIBox2.FromDimensions(panel.TopLeft, new Vector2(3 * scale, panel.Height)), tint);
        var titleInset = 10 + DrawGrip(screen, panel.TopLeft, scale, tint);
        DrawFitted(screen, _bold, panel.TopLeft + (new Vector2(titleInset, 4) * scale), header,
            panel.Width - ((titleInset + 10) * scale), scale, tint);
        screen.DrawLine(panel.TopLeft + (new Vector2(10, 24) * scale), panel.TopRight + (new Vector2(-10, 24) * scale), tint.WithAlpha(0.4f));
        if (rows.Length == 0)
        {
            var status = _readout.Jammed ? _interference : Visor.Comp.SquadSize == 1 ? _awaitingMembers : _connecting;
            DrawFitted(screen, _font, panel.TopLeft + (new Vector2(11, 28) * scale), status, panel.Width - (21 * scale), scale, tint);
        }

        for (var i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            var top = panel.TopLeft + (new Vector2(0, 27 + (i * RowHeight)) * scale);
            var bearing = top + (new Vector2(17, 9) * scale);
            var color = row.Badge == null && row.ConditionLabel == null ? tint : TacticalVisorColors.ForOutline(row.Contact);
            if (_hud.ResolvePosition(row.Contact) is { } fix && fix.MapId == origin.MapId)
            {
                var direction = Vector2.TransformNormal(fix.Position - origin.Position, projection);
                DrawBearing(screen, bearing, direction, scale, color);
            }
            else
                screen.DrawLine(bearing - new Vector2(4 * scale, 0), bearing + new Vector2(4 * scale, 0), Color.Gray);

            if (row.Badge is { } badge)
                screen.DrawString(_font, top + new Vector2(BadgeInset * scale, 0), badge, scale, color);
            var namePos = top + new Vector2(_squadLayout.NameOffset, 0);
            var rangeWidth = screen.GetDimensions(_font, row.Range, scale).X;
            var rangePos = new Vector2(panel.Right - (RangeInset * scale) - rangeWidth, top.Y);
            var conditionColor = TacticalVisorColors.ForName(row.Contact);
            screen.DrawString(_font, rangePos, row.Range, scale, conditionColor);
            var nameRight = rangePos.X;
            if (row.ConditionLabel is { } condition)
            {
                nameRight -= screen.GetDimensions(_font, condition, scale).X + (ColumnGap * scale);
                screen.DrawString(_font, new Vector2(nameRight, top.Y), condition, scale, conditionColor);
            }
            var name = FitText(screen, row.Contact.Name, nameRight - namePos.X - (NameGap * scale), scale);
            screen.DrawString(_font, namePos, name, scale, conditionColor);
        }
    }

    private (float NameOffset, float Width) MeasureSquad(DrawingHandleScreen screen, TacticalVisorSquadRow[] rows, float scale)
    {
        var badgeWidth = 0f;
        var contentWidth = 0f;
        // Reserve room for three-digit distances so walking doesn't resize the roster.
        var minRangeWidth = screen.GetDimensions(_font, _rangeSample, scale).X;
        foreach (var row in rows)
        {
            if (row.Badge is { } badge)
                badgeWidth = MathF.Max(badgeWidth, screen.GetDimensions(_font, badge, scale).X + (ColumnGap * scale));

            var rangeWidth = MathF.Max(minRangeWidth, screen.GetDimensions(_font, row.Range, scale).X);
            var width = screen.GetDimensions(_font, row.Contact.Name, scale).X + rangeWidth;
            if (row.ConditionLabel is { } condition)
                width += screen.GetDimensions(_font, condition, scale).X + (ColumnGap * scale);
            contentWidth = MathF.Max(contentWidth, width);
        }

        var nameOffset = (BadgeInset * scale) + badgeWidth;
        var desiredWidth = nameOffset + contentWidth + ((NameGap + RangeInset) * scale);
        return (nameOffset, MathF.Min(desiredWidth, MaxSquadWidth * scale));
    }

    private void DrawOtherSquads(in OverlayDrawArgs args, Matrix3x2 projection, UIBox2 bounds, float headHeight, float scale)
    {
        if (_hud.GetTracker(Wearer, Visor.Owner) is not { } tracker)
            return;

        if (_markers != tracker.Markers)
        {
            _markers = tracker.Markers;
            _designations = new string[_markers.Length];
            for (var i = 0; i < _markers.Length; i++)
            {
                var marker = _markers[i];
                _designations[i] = marker.Unit.Designation(marker.Fireteam, marker.Officer);
            }
        }

        var screen = args.ScreenHandle;
        for (var i = 0; i < _markers.Length; i++)
        {
            var marker = _markers[i];
            if (!_hud.TryGetOtherSquadSprite(tracker, marker, args.MapId, out var peer) || peer.Owner == Wearer)
                continue;

            var target = Vector2.Transform(_hud.GetWearerPosition(peer.Owner).Position, projection);
            if (!bounds.Contains(target))
                continue;

            var condition = _hud.GetMarkerCondition(peer.Owner);
            var color = TacticalVisorColors.ForOtherSquad(condition);
            _hud.DrawOutline(args, peer, target, projection, color);
            var alert = condition switch
            {
                TacticalVisorCondition.Hurt => _hurt,
                TacticalVisorCondition.Critical => _critical,
                TacticalVisorCondition.Dead => _dead,
                _ => null,
            };
            var down = condition is TacticalVisorCondition.Critical or TacticalVisorCondition.Dead;
            DrawSquadId(screen, target, bounds, headHeight, scale, _designations[i], color, down, alert);
        }
    }

    private void DrawSquadId(DrawingHandleScreen screen, Vector2 target, UIBox2 bounds, float headHeight,
        float scale, string designation, Color color, bool down, string? alert = null)
    {
        var size = screen.GetDimensions(_font, designation, scale) + (new Vector2(10, 4) * scale);
        var offset = size.X;
        if (alert != null)
            size.X += screen.GetDimensions(_bold, alert, scale).X + (5 * scale);
        if (size.X > bounds.Width || size.Y > bounds.Height)
            return;

        var topLeft = SquadIdPosition(target, size, bounds, headHeight, scale, down);
        screen.DrawRect(UIBox2.FromDimensions(topLeft, size), PanelBackground);
        screen.DrawRect(UIBox2.FromDimensions(topLeft, new Vector2(2 * scale, size.Y)), color);
        screen.DrawString(_font, topLeft + (new Vector2(5, 2) * scale), designation, scale, color);
        if (alert != null)
            screen.DrawString(_bold, topLeft + new Vector2(offset, scale), alert, scale, color);
    }

    internal static Vector2 SquadIdPosition(Vector2 target, Vector2 size, UIBox2 bounds, float headHeight, float scale, bool down)
    {
        // A prone sprite is wider. Keep the tag on the right unless it would leave the viewport.
        var gap = (headHeight * (down ? 1f : 0.65f)) + (4 * scale);
        var x = target.X + gap;
        if (x + size.X > bounds.Right)
            x = target.X - gap - size.X;
        return new Vector2(Math.Clamp(MathF.Round(x), bounds.Left, bounds.Right - size.X),
            Math.Clamp(MathF.Round(target.Y - (size.Y / 2)), bounds.Top, bounds.Bottom - size.Y));
    }

    internal static Vector2 MarkerPosition(Vector2 target, Vector2 size, UIBox2 bounds, float headHeight, float scale, bool below)
    {
        // Leave the space above a downed wearer for speech and emotes.
        var gap = headHeight + (5 * scale);
        var aboveY = target.Y - gap - size.Y;
        var belowY = target.Y + gap;
        var y = (below || aboveY < bounds.Top) && belowY + size.Y <= bounds.Bottom ? belowY : aboveY;
        return new Vector2(Math.Clamp(MathF.Round(target.X - (size.X / 2)), bounds.Left, bounds.Right - size.X),
            Math.Clamp(MathF.Round(y), bounds.Top, bounds.Bottom - size.Y));
    }

    private void DrawNameMarker(DrawingHandleScreen screen, Vector2 target, float headHeight, UIBox2 bounds,
        TacticalVisorSquadRow row, float scale)
    {
        var roleColor = TacticalVisorColors.ForOutline(row.Contact);
        var roleWidth = screen.GetDimensions(_font, row.RoleName, scale).X;
        var padding = 5 * scale;
        var width = roleWidth + (2 * padding);
        if (row.Nameplate != null)
            width += screen.GetDimensions(_font, row.Nameplate, scale).X + (2 * padding);
        var size = new Vector2(MathF.Min(bounds.Width, width), 19 * scale);
        if (size.X <= 4 * padding || bounds.Height < size.Y)
            return;

        var down = row.Contact.Condition is TacticalVisorCondition.Critical or TacticalVisorCondition.Dead;
        if (row.Designation is { } designation)
            DrawSquadId(screen, target, bounds, headHeight, scale, designation, roleColor, down);

        var topLeft = MarkerPosition(target, size, bounds, headHeight, scale, down);
        var label = UIBox2.FromDimensions(topLeft, size);
        screen.DrawRect(label, PanelBackground);
        screen.DrawRect(label, roleColor, filled: false);
        var rolePos = label.TopLeft + new Vector2(padding, scale);
        if (row.Nameplate is { } name)
        {
            if (width > bounds.Width)
            {
                var textWidth = size.X - (4 * padding);
                roleWidth = MathF.Min(roleWidth, textWidth * 0.55f);
                name = FitText(screen, name, textWidth - roleWidth, scale);
            }
            var separator = label.Right - roleWidth - (2 * padding);
            screen.DrawString(_font, rolePos, name, scale, TacticalVisorColors.ForName(row.Contact));
            screen.DrawLine(new Vector2(separator, label.Top + (4 * scale)), new Vector2(separator, label.Bottom - (4 * scale)), roleColor);
            rolePos.X = separator + padding;
        }
        var role = width > bounds.Width
            ? FitText(screen, row.RoleName, MathF.Min(roleWidth, size.X - (2 * padding)), scale)
            : row.RoleName;
        screen.DrawString(_font, rolePos, role, scale, roleColor);
        var below = label.Top > target.Y;
        var tip = new Vector2(target.X, below ? label.Top - (5 * scale) : label.Bottom + (5 * scale));
        var arm = below ? 4 : -4;
        screen.DrawLine(tip + (new Vector2(-4, arm) * scale), tip, roleColor);
        screen.DrawLine(tip, tip + (new Vector2(4, arm) * scale), roleColor);
    }

    private string FitText(DrawingHandleScreen screen, string text, float width, float scale)
    {
        // Keep the same glyph advances used to position the divider, even in a narrow viewport.
        if (screen.GetDimensions(_font, text, scale).X <= width)
            return text;

        var remaining = width - screen.GetDimensions(_font, "…", scale).X;
        if (remaining < 0)
            return string.Empty;

        var length = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            remaining -= _font.GetCharMetrics(rune, scale)?.Advance ?? 0;
            if (remaining < 0)
                break;
            length += rune.Utf16SequenceLength;
        }
        return text[..length] + "…";
    }

    private static void DrawBearing(DrawingHandleScreen screen, Vector2 center, Vector2 direction, float scale, Color color)
    {
        if (direction.LengthSquared() < 0.01f)
        {
            screen.DrawCircle(center, 2 * scale, color);
            return;
        }

        var forward = Vector2.Normalize(direction) * scale;
        var side = new Vector2(-forward.Y, forward.X);
        var tip = center + (6 * forward);
        screen.DrawLine(center - (6 * forward), tip, color);
        screen.DrawLine(tip, tip - (5 * forward) + (3 * side), color);
        screen.DrawLine(tip, tip - (5 * forward) - (3 * side), color);
    }

    internal static UIBox2 GetSquadPanelBounds(UIBox2i viewport, float uiScale, int peers, out float scale)
    {
        var size = new Vector2(MinSquadWidth, SquadHeight(peers));
        scale = MathF.Min(uiScale, MathF.Min(viewport.Width / (SquadLeftInset + size.X + PanelMargin),
            viewport.Height / (size.Y + (2 * PanelMargin))));
        var topLeft = new Vector2(viewport.Left + (SquadLeftInset * scale), viewport.Top + ((viewport.Height - (size.Y * scale)) / 2));
        return UIBox2.FromDimensions(topLeft, size * scale);
    }

    private static float SquadHeight(int peers) => 31 + (Math.Max(1, peers) * RowHeight);

    internal static float GetLinkedHudScale(UIBox2i viewport, float uiScale, int peers)
    {
        // The panels fit if there's room either beside the squad or below its centered lower edge.
        var beside = viewport.Width / (SquadLeftInset + MinSquadWidth + InstrumentSize.X + (2 * PanelMargin));
        var below = viewport.Height / (SquadHeight(peers) + (2 * (InstrumentSize.Y + (2 * PanelMargin))));
        return MathF.Min(uiScale, MathF.Max(beside, below));
    }
}
