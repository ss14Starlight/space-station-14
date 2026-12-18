using System.Numerics;

// ReSharper disable once CheckNamespace
namespace Content.Client._Starfall.Particles;

public sealed partial class ParticleOverlay
{
    private static (float Cos, float Sin) GetGridVelocityRotation(Vector2 direction, float eyeCos, float eyeSin, Matrix3x2 gridToWorld)
    {
        var gridDirection = new Vector2(direction.X * eyeCos - direction.Y * eyeSin,
            direction.X * eyeSin + direction.Y * eyeCos);
        var worldDirection = Vector2.TransformNormal(gridDirection, gridToWorld);

        // Rotate the sprite's positive Y axis to the direction of travel.
        return (worldDirection.Y, -worldDirection.X);
    }

    private static bool IntersectsParticleBounds(in Box2 view, Vector2 position, float halfWidth, float halfHeight, float cos, float sin)
    {
        var extent = new Vector2(
            MathF.Abs(halfWidth * cos) + MathF.Abs(halfHeight * sin),
            MathF.Abs(halfWidth * sin) + MathF.Abs(halfHeight * cos));
        return view.Intersects(new Box2(position - extent, position + extent));
    }
}
