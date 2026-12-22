using System.Numerics;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Shuttles;

[Serializable, NetSerializable]
public readonly record struct SectorCoordinate(float X, float Y)
{
    public static readonly SectorCoordinate Zero = new(0f, 0f);

    public bool IsFinite => float.IsFinite(X) && float.IsFinite(Y);

    public float DistanceTo(SectorCoordinate other)
    {
        var x = X - other.X;
        var y = Y - other.Y;
        return MathF.Sqrt((x * x) + (y * y));
    }

    public Vector2 ToVector2() => new(X, Y);

    public static SectorCoordinate FromVector2(Vector2 position) => new(position.X, position.Y);
}
