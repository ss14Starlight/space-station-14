using Robust.Shared.Map;

// ReSharper disable once CheckNamespace
namespace Content.Client._Starfall.Particles;

public sealed partial class ParticleSystem
{
    private void RefreshEmitterCoordinates(ActiveEmitter emitter)
    {
        var previousMap = emitter.MapCoords.MapId;
        if (emitter.AttachedEntity is { } attached)
        {
            if (TryComp(attached, out TransformComponent? transform) && transform.MapID != MapId.Nullspace)
            {
                emitter.MapCoords = _transform.GetMapCoordinates(attached, transform);
                emitter.Coordinates = GetEmitterCoordinates(emitter.Proto, emitter.MapCoords, attached);
            }
            else
            {
                emitter.AttachedEntity = null;
                emitter.Exhausted = true;
                if (transform != null)
                    emitter.Coordinates = EntityCoordinates.Invalid;
            }
        }

        if (emitter.AttachedEntity == null)
            emitter.MapCoords = _transform.ToMapCoordinates(emitter.Coordinates, logError: false);

        if (emitter.MapCoords.MapId == MapId.Nullspace)
            emitter.Exhausted = true;

        if (emitter.MapCoords.MapId != previousMap)
            emitter.VelocityInitialized = false;
    }
}
