using Content.Shared._Starfall.Particles;

// ReSharper disable once CheckNamespace
namespace Content.Client._Starfall.Particles;

internal sealed class BakedParticleCurve<T>(T[] samples, bool[]? breakpoints, Func<float, T>? sampleKeys)
{
    public readonly T[] Samples = samples;

    /// <summary>Checks whether the indexed interval contains a breakpoint.</summary>
    public bool NeedsExactSample(int index) => breakpoints?[index] == true;

    /// <summary>
    /// Evaluates the original keys at a normalized time in [0, 1] after
    /// <see cref="NeedsExactSample"/> has confirmed a breakpoint in its lookup interval.
    /// </summary>
    public T SampleKeys(float time) => sampleKeys!(time);
}

/// <summary>
/// Caches the area under the emission curve up to each authored keyframe.
/// </summary>
internal sealed class ParticleEmissionCurve
{
    private readonly (double Time, double Value, double Area)[] _keys;

    public ParticleEmissionCurve(IReadOnlyList<ParticleCurveKey> keys)
    {
        _keys = new (double, double, double)[keys.Count];
        var first = keys[0];
        _keys[0] = (first.Time, first.Value, (double) first.Time * first.Value);

        for (var i = 1; i < keys.Count; i++)
        {
            var (previousTime, previousValue, previousArea) = _keys[i - 1];
            var key = keys[i];
            var area = (key.Time - previousTime) * (previousValue + key.Value) * 0.5d;
            _keys[i] = (key.Time, key.Value, previousArea + area);
        }
    }

    /// <summary>Returns the duration of the interval weighted by the emission rate multiplier.</summary>
    public double Integrate(TimeSpan start, TimeSpan end, TimeSpan duration)
    {
        var period = duration > TimeSpan.Zero ? duration : TimeSpan.FromSeconds(1);
        var from = start / period;
        var (lastTime, lastValue, _) = _keys[^1];
        if (from >= lastTime)
            return (end - start).TotalSeconds * lastValue;

        var to = end / period;
        var (firstTime, firstValue, _) = _keys[0];
        if (_keys.Length == 1 || to <= firstTime)
            return (end - start).TotalSeconds * firstValue;

        return (IntegralAt(to) - IntegralAt(from)) * period.TotalSeconds;
    }

    private double IntegralAt(double time)
    {
        var (firstTime, firstValue, _) = _keys[0];
        if (time <= firstTime)
            return time * firstValue;

        var (lastTime, lastValue, lastArea) = _keys[^1];
        if (time >= lastTime)
            return lastArea + ((time - lastTime) * lastValue);

        // Use the last key at or before the requested time so duplicate keys remain a step.
        var left = 0;
        var right = _keys.Length - 1;
        while (right - left > 1)
        {
            var middle = left + ((right - left) / 2);
            if (_keys[middle].Time <= time)
                left = middle;
            else
                right = middle;
        }

        var (startTime, startValue, startArea) = _keys[left];
        var (endTime, endValue, _) = _keys[right];
        var elapsed = time - startTime;
        var value = startValue + ((endValue - startValue) * (elapsed / (endTime - startTime)));
        return startArea + (elapsed * (startValue + value) * 0.5d);
    }
}
