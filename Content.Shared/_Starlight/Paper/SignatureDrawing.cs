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

    public static string Serialize(IEnumerable<List<Vector2>> strokes) =>
        string.Join(';', strokes.Select(s => string.Join(' ', s.Select(p => $"{(int) p.X},{(int) p.Y}"))));

    public static string Sanitize(string? drawing) => Serialize(Parse(drawing));

    public static List<Vector2> Simplify(List<Vector2> stroke, float tolerance = 1f)
    {
        if (stroke.Count < 3)
            return new List<Vector2>(stroke);

        var result = new List<Vector2> { stroke[0] };
        SimplifyRange(stroke, 0, stroke.Count - 1, tolerance, result);
        if (result.Count > 1 || stroke[^1] != stroke[0])
            result.Add(stroke[^1]);
        return result;
    }

    private static void SimplifyRange(List<Vector2> stroke, int start, int end, float tolerance, List<Vector2> result)
    {
        var farthest = -1;
        var farthestDistance = tolerance;
        for (var i = start + 1; i < end; i++)
        {
            var distance = DistanceToSegment(stroke[i], stroke[start], stroke[end]);
            if (distance <= farthestDistance)
                continue;

            farthest = i;
            farthestDistance = distance;
        }

        if (farthest < 0)
            return;

        SimplifyRange(stroke, start, farthest, tolerance, result);
        result.Add(stroke[farthest]);
        SimplifyRange(stroke, farthest, end, tolerance, result);
    }

    private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var lengthSquared = ab.LengthSquared();
        if (lengthSquared == 0)
            return Vector2.Distance(point, a);

        var t = Math.Clamp(Vector2.Dot(point - a, ab) / lengthSquared, 0f, 1f);
        return Vector2.Distance(point, a + (ab * t));
    }
}
