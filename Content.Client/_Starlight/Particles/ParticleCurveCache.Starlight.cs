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
