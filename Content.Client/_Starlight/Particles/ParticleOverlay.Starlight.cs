using System.Numerics;
using Content.Shared._Starfall.Particles;
using Robust.Shared.Map;

// ReSharper disable once CheckNamespace
namespace Content.Client._Starfall.Particles;

public sealed partial class ParticleOverlay
{
    private bool HasParticlesOnMap(ActiveEmitter emitter, MapId mapId)
    {
        foreach (var particle in emitter.LiveParticles)
        {
            switch (particle.SimulationSpace)
            {
                case ParticleSimulationSpace.Map when particle.SpawnMapCoordinates.MapId == mapId:
                case ParticleSimulationSpace.Grid when TryGetGridFrame(particle.SpawnCoordinates.EntityId, out var frame)
                    && frame.MapId == mapId:
                    return true;
            }
        }

        return false;
    }

    private bool TryGetGridFrame(EntityUid anchor, out (Matrix3x2 Matrix, MapId MapId) frame)
    {
        if (_coordinateMatrices.TryGetValue(anchor, out frame))
            return true;

        if (!_entityManager.TryGetComponent(anchor, out TransformComponent? transform) || transform.MapID == MapId.Nullspace)
            return false;

        frame = (_transform.GetWorldMatrix(transform), transform.MapID);
        _coordinateMatrices.Add(anchor, frame);
        return true;
    }

    private static (float Cos, float Sin) GetGridVelocityRotation(Vector2 direction, float eyeCos, float eyeSin, Matrix3x2 gridToWorld)
    {
        var gridDirection = new Vector2((direction.X * eyeCos) - (direction.Y * eyeSin),
            (direction.X * eyeSin) + (direction.Y * eyeCos));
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
