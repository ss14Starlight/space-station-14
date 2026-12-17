using System.Numerics;
using Content.Shared._Starfall.Particles;

// ReSharper disable once CheckNamespace
namespace Content.Client._Starfall.Particles;

public sealed partial class ParticleSystem
{
    private void EmitParticles(ActiveEmitter emitter, int count, float eyeAngle, Angle? attachmentRotation)
    {
        count = Math.Min(count, _globalBudget - _liveParticleCount);
        if (count <= 0)
            return;

        var space = emitter.Proto.ResolvedSimulationSpace;
        var spawnOffset = emitter.Overrides?.SpawnOffset ?? emitter.SpawnOffset;
        if (spawnOffset != Vector2.Zero)
        {
            spawnOffset = attachmentRotation?.RotateVec(spawnOffset) ?? ToEmitterSpace(emitter, spawnOffset);
            if (space == ParticleSimulationSpace.Local)
                spawnOffset = RotateVector(spawnOffset, eyeAngle);
        }

        for (var i = 0; i < count; i++)
            EmitParticle(emitter, eyeAngle, space, spawnOffset);
    }

    private Angle? GetAttachmentWorldRotation(ActiveEmitter emitter)
    {
        if (!emitter.Proto.RotateWithEmitter || !TryComp(emitter.AttachedEntity, out TransformComponent? xform))
            return null;

        return _transform.GetWorldRotation(xform);
    }

    private Angle? GetAttachmentRotationInEmitterSpace(ActiveEmitter emitter, Angle? worldRotation)
    {
        if (worldRotation.HasValue && emitter.Proto.ResolvedSimulationSpace == ParticleSimulationSpace.Grid)
            return worldRotation.Value - _transform.GetWorldRotation(emitter.Coordinates.EntityId);

        return worldRotation;
    }

    private static void ResolveEmitAngle(ActiveEmitter emitter, float eyeAngle, Angle? attachmentRotation)
    {
        var baseAngle = emitter.Overrides?.EmitAngle ?? emitter.Proto.EmitAngle;
        emitter.EffectiveEmitAngle = (float)baseAngle.Theta;
        if (attachmentRotation is { } rotation)
            emitter.EffectiveEmitAngle -= (float)rotation.Theta + eyeAngle;
    }
}
