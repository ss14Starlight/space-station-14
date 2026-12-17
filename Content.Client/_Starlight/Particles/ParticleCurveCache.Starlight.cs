// ReSharper disable once CheckNamespace
namespace Content.Client._Starfall.Particles;

internal sealed class BakedParticleCurve<T>(T[] samples, bool[]? breakpoints, Func<float, T>? sampleKeys)
{
    public readonly T[] Samples = samples;

    public bool NeedsExactSample(int index) => breakpoints?[index] == true;

    public T SampleKeys(float time) => sampleKeys!(time);
}
