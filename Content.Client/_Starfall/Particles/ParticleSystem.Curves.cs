using System.Numerics;
using Content.Shared._Starfall.Particles;

namespace Content.Client._Starfall.Particles;

/// <summary>
/// Contains methods for baking and sampling particle curves, as well as a simple 2D value noise function for particle turbulence.
/// </summary>
public sealed partial class ParticleSystem
{
    #region =^..^= Curve Samplers =^..^=
    private ParticleCurveCache GetCurveCache(ParticleEffectPrototype prototype)
    {
        if (_curveCache.TryGetValue(prototype.ID, out var cached))
            return cached;

        cached = new ParticleCurveCache
        {
            // Starlight start
            Alpha = BakeCurve(prototype.AlphaOverLifetime, static key => key.Time, SampleCurve),
            Size = BakeCurve(prototype.SizeOverLifetime, static key => key.Time, SampleCurve),
            Speed = BakeCurve(prototype.SpeedOverLifetime, static key => key.Time, SampleCurve),
            Emission = prototype.EmissionOverTime.Count == 0 ? null : new ParticleEmissionCurve(prototype.EmissionOverTime),
            Colors = BakeCurve(prototype.ColorOverLifetime, static key => key.Time, SampleColorCurve),
            Force = BakeCurve(prototype.ForceOverLifetime, static key => key.Time, SampleVector2Curve),
            Velocity = BakeCurve(prototype.VelocityOverLifetime, static key => key.Time, SampleVector2Curve),
            // Starlight end
        };
        _curveCache.Add(prototype.ID, cached);
        return cached;
    }

    private static BakedParticleCurve<T>? BakeCurve<TKey, T>(List<TKey> keys, Func<TKey, float> getTime, Func<List<TKey>, float, T> sample) // Starlight, share baker across curve type.
    {
        // Starlight start
        if (keys.Count == 0)
            return null;
        if (keys.Count == 1)
            return new([sample(keys, 0f)], null, null);

        var samples = new T[ParticleCurveCache.Resolution];
        var lastSample = samples.Length - 1;
        for (var i = 0; i < samples.Length; i++)
            samples[i] = sample(keys, i / (float)lastSample);

        bool[]? breakpoints = null;
        var previousTime = -1f;
        foreach (var key in keys)
        {
            var time = getTime(key);
            var index = (int)(time * lastSample);
            var sampleTime = index / (float)lastSample;

            if (time != sampleTime)
                (breakpoints ??= new bool[samples.Length])[index] = true;

            if (index > 0 && (time < sampleTime || (time == sampleTime && time == previousTime)))
                (breakpoints ??= new bool[samples.Length])[index - 1] = true;

            previousTime = time;
        }

        return new(samples, breakpoints, breakpoints == null ? null : time => sample(keys, time));
        // Starlight end
    }

    // ᓚᘏᗢ <(math scares me
    public static float SampleCurve(List<ParticleCurveKey> curve, float t)
    {
        switch (curve.Count)
        {
            case 0:
                return 1f;
            case 1:
                return curve[0].Value;
        }

        ParticleCurveKey? prev = null, next = null;
        foreach (var key in curve)
        {
            if (key.Time <= t)
                prev = key;
            else
            {
                next = key;
                break;
            }
        }
        if (prev == null)
            return curve[0].Value;
        if (next == null)
            return prev.Value;

        var span = next.Time - prev.Time;
        if (span <= 0f)
            return prev.Value;
        return prev.Value + ((next.Value - prev.Value) * ((t - prev.Time) / span));
    }

    public static Color SampleColorCurve(List<ColorCurveKey> curve, float t)
    {
        if (curve.Count == 0)
            return Color.White;
        if (curve.Count == 1)
            return curve[0].Color;

        ColorCurveKey? prev = null, next = null;
        foreach (var key in curve)
        {
            if (key.Time <= t)
                prev = key;
            else
            {
                next = key;
                break;
            }
        }
        if (prev == null)
            return curve[0].Color;
        if (next == null)
            return prev.Color;

        var span = next.Time - prev.Time;
        if (span <= 0f)
            return prev.Color;
        return Color.InterpolateBetween(prev.Color, next.Color, (t - prev.Time) / span);
    }

    public static Vector2 SampleVector2Curve(List<Vector2CurveKey> curve, float t)
    {
        if (curve.Count == 0)
            return Vector2.Zero;
        if (curve.Count == 1)
            return curve[0].Value;

        Vector2CurveKey? prev = null, next = null;
        foreach (var key in curve)
        {
            if (key.Time <= t)
                prev = key;
            else
            {
                next = key;
                break;
            }
        }
        if (prev == null)
            return curve[0].Value;
        if (next == null)
            return prev.Value;

        var span = next.Time - prev.Time;
        if (span <= 0f)
            return prev.Value;
        return Vector2.Lerp(prev.Value, next.Value, (t - prev.Time) / span);
    }

    #endregion

    #region =^..^= Value Noise =^..^=

    private const int NoiseTableSize = 64;
    private static readonly float[] NoiseTable = CreateNoiseTable();

    /// <summary>
    /// A simple 2D value noise function for particle turbulence. Not Perlin or Simplex, just a grid of random values with smooth interpolation.
    /// </summary>
    private static float ValueNoise(float x, float y)
    {
        var ix = (int)MathF.Floor(x);
        var iy = (int)MathF.Floor(y);
        var fx = x - ix;
        var fy = y - iy;

        // Smooth interpolation
        fx = fx * fx * (3f - (2f * fx));
        fy = fy * fy * (3f - (2f * fy));

        var a = SampleNoiseTable(ix,     iy);
        var b = SampleNoiseTable(ix + 1, iy);
        var c = SampleNoiseTable(ix,     iy + 1);
        var d = SampleNoiseTable(ix + 1, iy + 1);

        // ᓚᘏᗢ <(maths scare me what do these letters mean
        return a + ((b - a) * fx) + ((c - a) * fy) + ((d - b - c + a) * fx * fy);
    }

    private static float SampleNoiseTable(int x, int y)
        => NoiseTable[(x & (NoiseTableSize - 1)) + ((y & (NoiseTableSize - 1)) * NoiseTableSize)];

    private static float[] CreateNoiseTable()
    {
        var table = new float[NoiseTableSize * NoiseTableSize];
        for (var y = 0; y < NoiseTableSize; y++)
        {
            for (var x = 0; x < NoiseTableSize; x++)
                table[x + (y * NoiseTableSize)] = NoiseHash(x, y);
        }
        return table;
    }

    // ᓚᘏᗢ <(random bullshit go (once, when the table is made, instead of per particle forever)
    private static float NoiseHash(int x, int y)
    {
        var n = x + (y * 57);
        n = (n << 13) ^ n;
        var polynomial = (n * n * 15731) + 789221;
        var hash = ((n * polynomial) + 1376312589) & 0x7fffffff;
        return 1f - (hash / 1073741824f);
    }

    #endregion
}
