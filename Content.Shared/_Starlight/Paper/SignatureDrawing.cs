using System.Linq;
using System.Numerics;

namespace Content.Shared._Starlight.Paper;

public static class SignatureDrawing
{
    public const int Width = 240;
    public const int Height = 80;
    public const int MaxLength = 4096;
    public const int MaxPoints = MaxLength / 8;

    public static List<List<Vector2>> Parse(string? drawing)
    {
        var strokes = new List<List<Vector2>>();
        if (string.IsNullOrEmpty(drawing))
            return strokes;

        foreach (var strokeText in drawing.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var stroke = new List<Vector2>();
            foreach (var pointText in strokeText.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var comma = pointText.IndexOf(',');
                if (comma < 0
                    || !int.TryParse(pointText.AsSpan(0, comma), out var x)
                    || !int.TryParse(pointText.AsSpan(comma + 1), out var y))
                    continue;

                stroke.Add(new Vector2(Math.Clamp(x, 0, Width), Math.Clamp(y, 0, Height)));
            }

            if (stroke.Count > 0)
                strokes.Add(stroke);
        }

        return strokes.Sum(s => s.Count) > MaxPoints ? new List<List<Vector2>>() : strokes;
    }

    public static string Serialize(IEnumerable<List<Vector2>> strokes)
    {
        return string.Join(';', strokes.Select(s => string.Join(' ', s.Select(p => $"{(int) p.X},{(int) p.Y}"))));
    }

    public static string Sanitize(string? drawing)
    {
        return Serialize(Parse(drawing));
    }
}
