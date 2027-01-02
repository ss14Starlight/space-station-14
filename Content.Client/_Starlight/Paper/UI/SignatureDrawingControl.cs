using System.Linq;
using System.Numerics;
using Content.Shared._Starlight.Paper;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Input;

namespace Content.Client._Starlight.Paper.UI;

public sealed class SignatureDrawingControl : Control
{
    private List<List<Vector2>> _strokes = new();
    private readonly List<Vector2> _vertices = new();
    private List<Vector2>? _currentStroke;
    private bool _full;

    public Color Color = Color.FromHex("#333333");
    public float Orientation;

    public bool Editable
    {
        get => MouseFilter == MouseFilterMode.Stop;
        set => MouseFilter = value ? MouseFilterMode.Stop : MouseFilterMode.Ignore;
    }

    public event Action<string>? OnDrawingChanged;

    public string Drawing
    {
        get => SignatureDrawing.Serialize(_strokes);
        set
        {
            _strokes = SignatureDrawing.Parse(value);
            _currentStroke = null;
        }
    }

    public SignatureDrawingControl()
    {
        MinSize = new Vector2(SignatureDrawing.Width, SignatureDrawing.Height);
        MaxSize = MinSize;
    }

    public void Clear()
    {
        Drawing = string.Empty;
        OnDrawingChanged?.Invoke(string.Empty);
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (!Editable || args.Function != EngineKeyFunctions.UIClick)
            return;

        _currentStroke = new List<Vector2>();
        _strokes.Add(_currentStroke);
        _full = false;
        AddPoint(args.RelativePosition);
        args.Handle();
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        if (_currentStroke != null)
            AddPoint(args.RelativePosition);
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);
        if (_currentStroke == null || args.Function != EngineKeyFunctions.UIClick)
            return;

        SimplifyCurrentStroke();
        _currentStroke = null;
        OnDrawingChanged?.Invoke(Drawing);
    }

    private void AddPoint(Vector2 relativePosition)
    {
        if (_currentStroke == null)
            return;

        if (_strokes.Sum(s => s.Count) >= SignatureDrawing.MaxPoints)
        {
            if (_full)
                return;

            SimplifyCurrentStroke();
            _full = _strokes.Sum(s => s.Count) >= SignatureDrawing.MaxPoints;
            if (_full)
                return;
        }

        var point = Vector2.Clamp(
            relativePosition / Size * new Vector2(SignatureDrawing.Width, SignatureDrawing.Height),
            Vector2.Zero,
            new Vector2(SignatureDrawing.Width, SignatureDrawing.Height));
        point = new Vector2(MathF.Round(point.X), MathF.Round(point.Y));

        if (_currentStroke.Count == 0 || _currentStroke[^1] != point)
            _currentStroke.Add(point);
    }

    private void SimplifyCurrentStroke()
    {
        if (_currentStroke == null)
            return;

        var simplified = SignatureDrawing.Simplify(_currentStroke);
        _currentStroke.Clear();
        _currentStroke.AddRange(simplified);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (Orientation != 0)
        {
            var (sin, cos) = MathF.SinCos(Orientation);
            var offset = new Vector2((PixelPosition.X * cos) - (PixelPosition.Y * sin), (PixelPosition.Y * cos) + (PixelPosition.X * sin));
            handle.SetTransform(GlobalPixelPosition - PixelPosition + offset, Orientation, Vector2.One);
        }

        var scale = new Vector2(PixelWidth, PixelHeight) / new Vector2(SignatureDrawing.Width, SignatureDrawing.Height);
        var halfWidth = 1.5f * UIScale;

        _vertices.Clear();
        foreach (var stroke in _strokes)
        {
            if (stroke.Count == 1)
                handle.DrawCircle(stroke[0] * scale, halfWidth, Color);

            for (var i = 1; i < stroke.Count; i++)
            {
                var a = stroke[i - 1] * scale;
                var b = stroke[i] * scale;
                var dir = b - a;
                if (dir == Vector2.Zero)
                    continue;

                var normal = new Vector2(-dir.Y, dir.X) / dir.Length() * halfWidth;
                _vertices.AddRange([a + normal, a - normal, b + normal, a - normal, b - normal, b + normal]);
            }
        }

        if (_vertices.Count > 0)
            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, _vertices, Color);
    }
}
