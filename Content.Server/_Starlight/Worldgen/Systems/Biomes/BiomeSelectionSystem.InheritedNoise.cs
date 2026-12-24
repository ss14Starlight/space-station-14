using Content.Server.Worldgen.Prototypes;

// ReSharper disable CheckNamespace
namespace Content.Server.Worldgen.Systems.Biomes;

public sealed partial class BiomeSelectionSystem
{
    #region Starlight
    private BiomePrototype GetBiomePrototype(string biomeId)
    {
        var biome = _proto.Index<BiomePrototype>(biomeId);
        if (biome.Parents == null)
            return biome;

        foreach (var parentBiomeId in biome.Parents)
        {
            var parentBiome = GetBiomePrototype(parentBiomeId);
            foreach (var noiseRange in parentBiome.NoiseRanges)
                biome.NoiseRanges[noiseRange.Key] = noiseRange.Value;
        }

        return biome;
    }
    #endregion
}
