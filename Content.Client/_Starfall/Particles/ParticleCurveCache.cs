using System.Numerics;

namespace Content.Client._Starfall.Particles;

/// <summary>
/// Pre-sampled lifetime curves shared by every emitter using the same prototype.
/// Starlight, the tables handle interpolation between breakpoints. Intervals containing a
/// breakpoint sample the original curve so short pulses and steps are preserved.
/// </summary>
internal sealed class ParticleCurveCache
{
    public const int Resolution = 128;

    // Starlight start
    public BakedParticleCurve<float>? Alpha { get; init; }
    public BakedParticleCurve<float>? Size { get; init; }
    public BakedParticleCurve<float>? Speed { get; init; }
    public BakedParticleCurve<float>? Emission { get; init; }
    public BakedParticleCurve<Color>? Colors { get; init; }
    public BakedParticleCurve<Vector2>? Force { get; init; }
    public BakedParticleCurve<Vector2>? Velocity { get; init; }
    // Starlight end

    /// <summary>Samples the curve at a time normalized to [0, 1].</summary>
    public static float Sample(BakedParticleCurve<float> curve, float time) // Starlight: Pass the original age through for exact sampling at breakpoints.
    {
        var position = time * (Resolution - 1); // Starlight
        var index = (int)position;
        return Sample(curve, index, position - index, time); // Starlight
    }

    /// <summary>Samples at a normalized time in [0, 1]. The index and fraction must come from that same time.</summary>
    public static float Sample(BakedParticleCurve<float> curve, int index, float amount, float time) // Starlight
    {
        // Starlight start
        if (curve.NeedsExactSample(index))
            return curve.SampleKeys(time);

        var samples = curve.Samples;
        // Starlight end
        index = Math.Min(index, samples.Length - 1);
        var next = Math.Min(index + 1, samples.Length - 1);
        return MathHelper.Lerp(samples[index], samples[next], amount);
    }

    /// <summary>Samples at a normalized time in [0, 1]. The index and fraction must come from that same time.</summary>
    public static Color Sample(BakedParticleCurve<Color> curve, int index, float amount, float time) // Starlight
    {
        // Starlight start
        if (curve.NeedsExactSample(index))
            return curve.SampleKeys(time);

        var samples = curve.Samples;
        // Starlight end
        index = Math.Min(index, samples.Length - 1);
        var next = Math.Min(index + 1, samples.Length - 1);
        return Color.InterpolateBetween(samples[index], samples[next], amount);
    }

    /// <summary>Samples at a normalized time in [0, 1]. The index and fraction must come from that same time.</summary>
    public static Vector2 Sample(BakedParticleCurve<Vector2> curve, int index, float amount, float time) // Starlight
    {
        // Starlight start
        if (curve.NeedsExactSample(index))
            return curve.SampleKeys(time);

        var samples = curve.Samples;
        // Starlight end
        index = Math.Min(index, samples.Length - 1);
        var next = Math.Min(index + 1, samples.Length - 1);
        return Vector2.Lerp(samples[index], samples[next], amount);
    }
}
