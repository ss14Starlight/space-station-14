using System.Linq;
using System.Numerics;
using Content.Shared._Starlight.Random;

namespace Content.Shared._Starlight.Genetics;

/// <summary>
/// Turns a set of genetic traits into a color. Similar genomes give similar (but still distinct) colors:
/// <list type="number">
/// <item>Each trait has a fixed hue on the color wheel. The traits are summed as vectors weighted by their value,
/// so the base hue moves smoothly as the genome changes.</item>
/// <item>A seed hashed from the exact genome adds a small jitter, so two different genomes are rarely identical.</item>
/// </list>
/// Everything here is deterministic across processes, so the client and server agree.
/// </summary>
public static class GeneticColor
{
    /// <summary>
    /// The color used for an entity with no traits at all.
    /// </summary>
    public static readonly Color EmptyGenomeColor = Color.FromHsv(new Vector4(0.3f, 0.2f, 0.75f, 1f));

    private const float MinSaturation = 0.45f;
    private const float MaxSaturation = 0.9f;
    private const float MinValue = 0.65f;
    private const float MaxValue = 0.95f;

    private const float HueJitter = 0.04f;
    private const float SaturationJitter = 0.05f;

    /// <summary>
    /// Computes the color for a genome.
    /// </summary>
    /// <param name="traits">The traits of the genome. Ordering of the dictionary does not matter.</param>
    /// <param name="hueOverride">
    /// Optional lookup for a designer-specified hue (0 to 1) for a trait. If it returns null, a hue derived
    /// from the trait's ID is used.
    /// </param>
    public static Color FromTraits(TraitDict traits, Func<string, float?>? hueOverride = null)
    {
        var entries = traits.Traits
            .Select(kv => (Id: kv.Key.Id, Value: kv.Value))
            .Where(e => e.Value.Value != 0)
            .OrderBy(e => e.Id, StringComparer.Ordinal)
            .ToList();

        if (entries.Count == 0)
            return EmptyGenomeColor;

        // Seed: a stable hash over the exact genome.
        var seed = unchecked((int) 2166136261);
        var sum = Vector2.Zero;
        var totalWeight = 0f;

        foreach (var (id, value) in entries)
        {
            var idHash = StableHash(id);
            seed = unchecked((seed ^ idHash) * 16777619);
            seed = unchecked((seed ^ value.Value) * 16777619);

            var hue = hueOverride?.Invoke(id) ?? DeterministicRandom.Roll(idHash);
            var angle = hue * MathF.Tau;
            var weight = MathF.Abs(value.Float());
            sum += new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * weight;
            totalWeight += weight;
        }

        // Base color from the weighted trait hues.
        var baseHue = MathF.Atan2(sum.Y, sum.X) / MathF.Tau;
        var coherence = totalWeight > 0f ? Math.Clamp(sum.Length() / totalWeight, 0f, 1f) : 0f;
        var saturation = MinSaturation + (MaxSaturation - MinSaturation) * coherence;

        // Jitter from the seed to keep distinct genomes distinct.
        var h = baseHue + (DeterministicRandom.Roll(seed, 1) * 2f - 1f) * HueJitter;
        var s = saturation + (DeterministicRandom.Roll(seed, 2) * 2f - 1f) * SaturationJitter;
        var v = MinValue + (MaxValue - MinValue) * DeterministicRandom.Roll(seed, 3);

        h -= MathF.Floor(h); // wrap to [0, 1)
        s = Math.Clamp(s, MinSaturation, MaxSaturation);
        v = Math.Clamp(v, MinValue, MaxValue);

        return Color.FromHsv(new Vector4(h, s, v, 1f));
    }

    /// <summary>
    /// 32-bit FNV-1a hash of a string. Unlike <see cref="string.GetHashCode()"/>, this is the same in every process.
    /// </summary>
    public static int StableHash(string str)
    {
        unchecked
        {
            var hash = 2166136261;
            foreach (var c in str)
            {
                hash ^= c;
                hash *= 16777619;
            }

            return (int) hash;
        }
    }
}
