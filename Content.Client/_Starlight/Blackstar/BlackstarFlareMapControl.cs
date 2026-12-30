using System.Numerics;
using Content.Client.Resources;
using Content.Client.UserInterface.Controls;
using Content.Shared._Starlight.Blackstar;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Input;

namespace Content.Client._Starlight.Blackstar;

public sealed partial class BlackstarFlareMapControl : MapGridControl // Starlight
{
    [Dependency] private IResourceCache _cache = default!;

    private static readonly Color ScreenColor = Color.FromHex("#0D2029");
    private static readonly Color GridColor = Color.FromHex("#234754");
    private static readonly Color StructureColor = Color.FromHex("#27404B");
    private static readonly Color WallColor = Color.FromHex("#49606B");
    private static readonly Color BlueVisorColor = Color.FromHex("#72B8FF");
    private static readonly Color RedVisorColor = Color.FromHex("#FF777C");
    private static readonly Color ImpactColor = Color.FromHex("#FFA348");
    private static readonly Color FlareColor = Color.FromHex("#82F5AC");
    private static readonly Color TargetColor = Color.FromHex("#FFCA6A");
    private static readonly Vector2 FlipY = new(1, -1);
    private readonly Font _font;
    private readonly List<(Vector2 Position, string Callsign, bool Blue)> _visors = [];
    private readonly List<UIBox2> _occupied = [];
    private readonly Vector2[] _diamond = new Vector2[4];
    private Vector2 _press;
    private int _step;

    protected override bool Draggable => true;
    public BlackstarFlareMapState? Scan { get; private set; }
    public BlackstarFlareContact? Selected;
    public (BlackstarRunComponent Run, Vector2 Heading)? CarpetRun;
    public bool PreviewCarpet;
    public event Action<int>? MarkerClicked;
    public event Action<int>? GridChanged;

    public BlackstarFlareMapControl() : base(4, 512, 32)
    {
        UseAvailableSize = true;
        SetSize = new Vector2(float.NaN);
        _font = _cache.GetFont("/Fonts/RobotoMono/RobotoMono-Bold.ttf", 9);
    }

    public void UpdateScan(BlackstarFlareMapState scan)
    {
        Scan = scan;
        _visors.Clear();
        if (!scan.VisrOnline)
            return;

        foreach (var report in scan.Visors)
        {
            var callsign = report.Unit.Number > 0
                ? report.Unit.Designation(report.Fireteam, report.Officer)
                : Loc.GetString("blackstar-flare-map-registration", ("number", report.Number));
            _visors.Add((report.Position, callsign, report.UsesFireteams));
        }
    }

    public void ShowAll()
    {
        if (Scan?.Planet == null)
            return;

        var min = Scan.Origin;
        var max = min;
        void Include(Vector2 position, float radius = 0)
        {
            min = Vector2.Min(min, position - new Vector2(radius));
            max = Vector2.Max(max, position + new Vector2(radius));
        }

        foreach (var marker in Scan.Markers)
            Include(marker.Position);
        foreach (var visor in _visors)
            Include(visor.Position);
        foreach (var impact in Scan.Impacts)
        {
            if (Timing.CurTime - impact.Time < BlackstarMapImpact.Duration)
                Include(impact.Position, impact.Radius);
        }

        Offset = (min + max) / 2;
        var extent = max - min;
        WorldRange = ActualRadarRange = MathF.Max(24, MathF.Max(extent.X, extent.Y) * 0.65f);
        WorldMaxRange = MathF.Max(512, WorldRange * 2);
    }

    private Vector2 Project(Vector2 position) => ScalePosition((position - Offset) * FlipY);

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (args.Function == EngineKeyFunctions.UIClick)
            _press = args.PointerLocation.Position;
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);
        if (args.Function != EngineKeyFunctions.UIClick || Scan?.Planet == null
            || Vector2.DistanceSquared(_press, args.PointerLocation.Position) > 25)
            return;

        var cursor = args.PointerLocation.Position - GlobalPixelPosition;
        var nearest = -1;
        var radius = 11 * UIScale;
        var radiusSquared = radius * radius;
        for (var i = 0; i < Scan.Markers.Count; i++)
        {
            var distanceSquared = Vector2.DistanceSquared(cursor, Project(Scan.Markers[i].Position));
            if (distanceSquared > radiusSquared)
                continue;

            nearest = i;
            radiusSquared = distanceSquared;
        }

        MarkerClicked?.Invoke(nearest);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        handle.DrawRect(PixelSizeBox, ScreenColor);
        if (Scan?.Planet == null)
        {
            DrawNoSignal(handle);
            return;
        }

        var step = Math.Max(1, (int) MathF.Pow(2, MathF.Floor(MathF.Log2(WorldRange)) - 2));
        if (_step != step)
        {
            _step = step;
            GridChanged?.Invoke(step);
        }

        UIBox2 bounds = PixelSizeBox;
        var half = new Vector2(MathF.Max(1f, MinimapScale) / 2);
        foreach (var structure in Scan.Structures)
        {
            var point = Project(structure.Position);
            var square = new UIBox2(point - half, point + half);
            if (bounds.Intersects(square))
                handle.DrawRect(square, structure.Solid ? WallColor : StructureColor);
        }

        var spacing = step * MinimapScale;
        var origin = Project(Vector2.Zero);
        for (var x = origin.X % spacing; x < PixelWidth; x += spacing)
            handle.DrawLine(new Vector2(x, 0), new Vector2(x, PixelHeight), GridColor);
        for (var y = origin.Y % spacing; y < PixelHeight; y += spacing)
            handle.DrawLine(new Vector2(0, y), new Vector2(PixelWidth, y), GridColor);

        foreach (var impact in Scan.Impacts)
        {
            var age = (float) ((Timing.CurTime - impact.Time) / BlackstarMapImpact.Duration);
            if (age is <= 0 or >= 1)
                continue;

            var radius = impact.Radius * MinimapScale * MathF.Min(1, age * 1.5f);
            var center = Project(impact.Position);
            var opacity = 1 - age * age;
            handle.DrawCircle(center, radius, ImpactColor.WithAlpha(0.13f * opacity));
            handle.DrawCircle(center, radius, ImpactColor.WithAlpha(opacity), false);
        }

        if (PreviewCarpet && Selected is { } markerTarget && CarpetRun is { } carpet)
            DrawCarpetPreview(handle, markerTarget.Position, carpet.Run, carpet.Heading);

        // Draw selectable flares last so a visor on the same tile cannot hide them.
        _occupied.Clear();
        DrawVisors(handle, bounds);
        var console = Project(Scan.Origin);
        var consoleBounds = new UIBox2(console - new Vector2(7 * UIScale), console + new Vector2(7 * UIScale));
        _occupied.Add(consoleBounds);
        handle.DrawRect(consoleBounds, Color.Cyan, false);
        handle.DrawCircle(console, 3 * UIScale, Color.Cyan);
        foreach (var marker in Scan.Markers)
        {
            var point = Project(marker.Position);
            if (!bounds.Contains(point))
                continue;

            var margin = new Vector2((marker == Selected ? 13 : 9) * UIScale);
            _occupied.Add(new UIBox2(point - margin, point + margin));
            handle.DrawCircle(point, 8 * UIScale, FlareColor.WithAlpha(0.25f));
            handle.DrawCircle(point, 4 * UIScale, FlareColor);
        }

        DrawCallsigns(handle, bounds);
        if (Selected is { } target)
            handle.DrawCircle(Project(target.Position), 12 * UIScale, TargetColor, false);
    }

    private void DrawCarpetPreview(DrawingHandleScreen handle, Vector2 center, BlackstarRunComponent run, Vector2 heading)
    {
        var half = heading * (BlackstarTargetingSystem.FootprintLength(run) / 2);
        var side = new Vector2(-heading.Y, heading.X) * (run.Width / 2);
        var start = center - half;
        var end = center + half;
        handle.DrawLine(Project(start - side), Project(start + side), TargetColor);
        handle.DrawLine(Project(start - side), Project(end - side), TargetColor);
        handle.DrawLine(Project(start + side), Project(end + side), TargetColor);
        handle.DrawLine(Project(end - side), Project(end + side), TargetColor);
        handle.DrawLine(Project(end - heading * 2 - side * 0.3f), Project(end), TargetColor);
        handle.DrawLine(Project(end - heading * 2 + side * 0.3f), Project(end), TargetColor);
        for (var i = 0; i < run.Count; i++)
        {
            var bomb = center + BlackstarTargetingSystem.BombOffset(run, heading, i);
            handle.DrawCircle(Project(bomb), 2 * UIScale, ImpactColor);
        }
    }

    private void DrawVisors(DrawingHandleScreen handle, UIBox2 bounds)
    {
        var radius = new Vector2(5 * UIScale);
        var x = Vector2.UnitX * radius;
        var y = Vector2.UnitY * radius;
        foreach (var visor in _visors)
        {
            var point = Project(visor.Position);
            if (!bounds.Contains(point))
                continue;

            _occupied.Add(new UIBox2(point - radius, point + radius));
            if (!visor.Blue)
            {
                var half = new Vector2(4 * UIScale);
                handle.DrawRect(new UIBox2(point - half, point + half), RedVisorColor);
                continue;
            }

            _diamond[0] = point - y;
            _diamond[1] = point + x;
            _diamond[2] = point + y;
            _diamond[3] = point - x;
            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, _diamond, BlueVisorColor);
        }
    }

    private void DrawCallsigns(DrawingHandleScreen handle, UIBox2 bounds)
    {
        var padding = new Vector2(3, 1) * UIScale;
        var gap = 7 * UIScale;
        foreach (var visor in _visors)
        {
            var point = Project(visor.Position);
            if (!bounds.Contains(point))
                continue;

            var size = handle.GetDimensions(_font, visor.Callsign, UIScale) + 2 * padding;
            var label = UIBox2.FromDimensions(point + new Vector2(gap, -size.Y / 2), size);
            if (!Fits(label, bounds))
            {
                label = label.Translated(new Vector2(-size.X - 2 * gap, 0));
                if (!Fits(label, bounds))
                    continue;
            }

            _occupied.Add(label);
            handle.DrawRect(label, ScreenColor.WithAlpha(0.88f));
            handle.DrawString(_font, label.TopLeft + padding, visor.Callsign, UIScale, visor.Blue ? BlueVisorColor : RedVisorColor);
        }
    }

    private bool Fits(UIBox2 label, UIBox2 bounds)
    {
        if (!bounds.Encloses(label))
            return false;

        foreach (var box in _occupied)
        {
            if (box.Intersects(label))
                return false;
        }
        return true;
    }
}
