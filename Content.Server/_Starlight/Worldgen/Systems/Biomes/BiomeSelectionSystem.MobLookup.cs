using Content.Server.Worldgen.Components;
using Content.Server.Worldgen.Prototypes;

// ReSharper disable CheckNamespace
namespace Content.Server.Worldgen.Systems.Biomes;

public sealed partial class BiomeSelectionSystem
{
    public BiomePrototype? GetBiomeForChunk(Entity<WorldChunkComponent> chunk)
    {
        if (!TryComp<BiomeSelectionComponent>(chunk.Comp.Map, out var selection))
            return null;

        foreach (var biomeId in selection.Biomes)
        {
            var biome = GetBiomePrototype(biomeId);
            if (CheckBiomeValidity(chunk.Comp.Map, biome, chunk.Comp.Coordinates))
                return biome;
        }

        return null;
    }
}
