using System.Numerics;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Shuttles;

[Serializable, NetSerializable]
public readonly record struct StarMapCoordinate(float X, float Y)
{
    public static readonly StarMapCoordinate Zero = new(0f, 0f);

    public bool IsFinite => float.IsFinite(X) && float.IsFinite(Y);

    public float DistanceTo(StarMapCoordinate other)
    {
        var x = X - other.X;
        var y = Y - other.Y;
        return MathF.Sqrt((x * x) + (y * y));
    }

    public Vector2 ToVector2() => new(X, Y);

    public static StarMapCoordinate FromVector2(Vector2 position) => new(position.X, position.Y);
}
