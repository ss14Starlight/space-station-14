using Content.Shared._Starfall.Particles;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations;
using Robust.Shared.Utility;

namespace Content.Client._Starfall.Particles;

/// <summary>
/// Checks if the particle effect prototype is valid for spawning and resolves sprite frames for particle effects.
/// </summary>
public sealed partial class ParticleSystem
{
    private bool ValidatePrototypeForSpawn(ParticleEffectPrototype prototype)
    {
        string? error = null;

        if (prototype.MaxCount <= 0)
            error = $"maxCount must be greater than zero (got {prototype.MaxCount})";
        else if (prototype.ParticleSize < 0f)
            error = $"particleSize cannot be negative (got {prototype.ParticleSize})";
        else if (prototype.Lifetime <= TimeSpan.Zero)
            error = $"lifetime must be greater than zero (got {prototype.Lifetime})";
        else if (prototype.EmissionRate < 0f)
            error = $"emissionRate cannot be negative (got {prototype.EmissionRate})";
        else if (!IsCurveValid(prototype.ColorOverLifetime, static key => key.Time) ||
                    !IsCurveValid(prototype.AlphaOverLifetime, static key => key.Time) ||
                    !IsCurveValid(prototype.SizeOverLifetime, static key => key.Time) ||
                    !IsCurveValid(prototype.SpeedOverLifetime, static key => key.Time) ||
                    !IsCurveValid(prototype.ForceOverLifetime, static key => key.Time) ||
                    !IsCurveValid(prototype.VelocityOverLifetime, static key => key.Time) ||
                    !IsCurveValid(prototype.EmissionOverTime, static key => key.Time))
            error = "curve keys must be sorted and have times between 0 and 1";

        if (error == null)
            return true;

        if (_invalidPrototypeWarnings.Add(prototype.ID))
            Log.Error($"Particle effect '{prototype.ID}' is invalid: {error}.");
        return false;
    }

    private static bool IsCurveValid<T>(IReadOnlyList<T> curve, Func<T, float> getTime)
    {
        var previous = 0f;
        for (var i = 0; i < curve.Count; i++)
        {
            var time = getTime(curve[i]);
            if (!float.IsFinite(time) || time is < 0f or > 1f || (i > 0 && time < previous)) // Starlight
                return false;
            previous = time;
        }

        return true;
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<ShaderPrototype>())
            _overlay.ClearShaderCache();

        if (!args.TryGetModified<ParticleEffectPrototype>(out var modified))
            return;

        foreach (var id in modified)
        {
            _frameCache.Remove(id);
            _curveCache.Remove(id);
            _frameResolveFailures.Remove(id);
            _invalidPrototypeWarnings.Remove(id);
        }

        foreach (var emitter in _emitters)
        {
            if (!modified.Contains(emitter.Proto.ID))
                continue;

            if (!_protoManager.TryIndex<ParticleEffectPrototype>(emitter.Proto.ID, out var prototype))
            {
                // Let already-spawned particles finish, but do not keep emitting from a prototype
                // that vanished underneath us. Hot reload is spooky enough without ghost emitters. =^..^=
                emitter.Exhausted = true;
                continue;
            }

            if (!ValidatePrototypeForSpawn(prototype) || ResolveFrames(prototype) is not { } sprite) // Starlight
            {
                emitter.Exhausted = true;
                continue;
            }

            // Starlight start
            if (emitter.Proto.ResolvedSimulationSpace != prototype.ResolvedSimulationSpace &&
                !Deleted(emitter.Coordinates.EntityId))
            {
                // Move the emission origin into the new space.
                var coords = _transform.ToMapCoordinates(emitter.Coordinates);
                if (coords.MapId != MapId.Nullspace)
                {
                    emitter.Coordinates = GetEmitterCoordinates(prototype, coords, emitter.AttachedEntity);
                    emitter.MapCoords = coords;
                }
            }
            // Starlight end

            ReloadBurstSchedule(emitter, prototype.Bursts); // Starlight
            emitter.Proto = prototype;
            emitter.Curves = GetCurveCache(prototype);
            // Starlight start
            emitter.ResolvedPrototypeMaxCount = prototype.MaxCount ?? CalculateMaxCount(prototype);
            emitter.Frames = sprite.Frames;
            emitter.Delays = sprite.Delays;
            // Starlight end
            emitter.AnimFrame = 0;
            emitter.AnimTimer = 0f;
        }
    }

    /// <summary>
    /// Resolves a prototype's sprite frames before applying it to an emitter.
    /// </summary>
    private (Texture[] Frames, float[] Delays)? ResolveFrames(ParticleEffectPrototype prototype) // Starlight
    {
        // Starlight start
        var protoId = prototype.ID;

        if (_frameCache.TryGetValue(protoId, out var cached))
            return cached;

        if (_frameResolveFailures.Contains(protoId))
            return null;
        // Starlight end

        Texture[] frames;
        float[] delays = [];

        switch (prototype.Sprite) // Starlight
        {
            case SpriteSpecifier.Rsi rsi:
            {
                RSI? resource;
                try
                {
                    var path = rsi.RsiPath.IsRooted
                        ? rsi.RsiPath
                        : SpriteSpecifierSerializer.TextureRoot / rsi.RsiPath;
                    resource = _resourceCache.GetResource<RSIResource>(path).RSI;
                }
                catch (Exception exception)
                {
                    MarkFrameResolutionFailed(protoId, exception.Message);
                    return null; // Starlight
                }

                if (!resource.TryGetState(rsi.RsiState, out var state))
                {
                    MarkFrameResolutionFailed(protoId, $"RSI state '{rsi.RsiState}' does not exist");
                    return null; // Starlight
                }

                frames = state.GetFrames(RsiDirection.South);
                delays = state.GetDelays();
                break;
            }
            case SpriteSpecifier.Texture tex:
            {
                try { frames = [_spriteSystem.Frame0(tex)]; }
                catch (Exception exception)
                {
                    MarkFrameResolutionFailed(protoId, exception.Message);
                    return null; // Starlight
                }
                break;
            }
            default:
                MarkFrameResolutionFailed(protoId, $"unsupported sprite specifier '{prototype.Sprite.GetType().Name}'"); // Starlight
                return null; // Starlight
        }

        _frameCache[protoId] = (frames, delays);
        return (frames, delays); // Starlight
    }

    private void MarkFrameResolutionFailed(string prototype, string reason)
    {
        if (_frameResolveFailures.Add(prototype))
            Log.Warning($"Particle effect '{prototype}' could not resolve its sprite: {reason}");
    }
}
