using System.Numerics;
using Content.Shared._Starfall.Particles;
using Robust.Shared.Map;

namespace Content.Client._Starfall.Particles;

/// <summary>
/// A single live particle. Class so it can be pooled in place.
/// </summary>
public sealed class ParticleData
{
    /// <summary>
    /// Screen-relative simulation offset from the particle origin, X = right, Y = up.
    /// Rendering converts this into the coordinate parent's local space before applying its world transform.
    /// </summary>
    public Vector2 LocalOffset;

    /// <summary>Starlight, Coordinate space selected when the particle spawned.</summary>
    internal ParticleSimulationSpace SimulationSpace;

    /// <summary>Spawn position on the grid that carries a grid-space particle.</summary>
    public EntityCoordinates SpawnCoordinates;

    /// <summary>Map coordinates captured at spawn for map-space simulation.</summary>
    public MapCoordinates SpawnMapCoordinates; // Starlight

    // ᓚᘏᗢ <(did you know you don't need to use timespans in systems? You can just a float in the code and a timespan in the prototype
    // and it will automatically convert it for you, from my understanding this avoids having to do extra conversions!
    public Vector2 Velocity;        // current movement vector in screen-space units/sec
    public float Age;               // seconds this particle has been alive
    public float Lifetime;          // total lifespan in seconds
    public float SpawnSpeed;        // speed magnitude at spawn, used by SpeedOverLifetime
    public float SpawnIntensity;    // emitter intensity captured at spawn, used to scale rendered size
    public float Rotation;          // current rotation in radians
    public float RotationSpeed;     // spin rate in radians per second
    public int CurveIndex;          // cached lookup-table position for the current age
    public float CurveLerp;         // interpolation amount toward the next lookup-table entry

    /// <summary>Size multiplier baked in at spawn from SizeVariance.</summary>
    public float SizeMultiplier = 1f;

    /// <summary>Noise seed so each particle gets different turbulence.</summary>
    public Vector2 NoiseOffset;

    public float AgeRatio => Lifetime > 0f ? Math.Clamp(Age / Lifetime, 0f, 1f) : 1f;

    /// <summary>
    /// Call after changing <see cref="Age"/> or <see cref="Lifetime"/> and before reading
    /// <see cref="CurveIndex"/> or <see cref="CurveLerp"/>.
    /// </summary>
    public void UpdateCurveSample()
    {
        var position = AgeRatio * (ParticleCurveCache.Resolution - 1);
        CurveIndex = (int)position;
        CurveLerp = position - CurveIndex;
    }

    public void Reset()
    {
        LocalOffset = default;
        SimulationSpace = default; // Starlight
        SpawnCoordinates = default;
        SpawnMapCoordinates = default; // Starlight
        Velocity = default;
        Age = 0f;
        Lifetime = 1f;
        SpawnSpeed = 0f;
        SpawnIntensity = 1f;
        Rotation = 0f;
        RotationSpeed = 0f;
        CurveIndex = 0;
        CurveLerp = 0f;
        SizeMultiplier = 1f;
        NoiseOffset = default;
    }
}
