using Content.Server.Worldgen.Components;
using Content.Server.Worldgen.Prototypes;

// ReSharper disable CheckNamespace
namespace Content.Server.Worldgen.Systems.Biomes;

public sealed partial class BiomeSelectionSystem
{
    /// <summary>
    /// Returns the first valid biome in priority order, or null if the chunk cannot resolve, has no selection,
    /// or no biome is valid.
    /// </summary>
    public BiomePrototype? GetBiomeForChunk(Entity<WorldChunkComponent?> chunk)
    {
        if (!Resolve(chunk.Owner, ref chunk.Comp))
            return null;

        if (chunk.Comp is not { } worldChunk
            || !TryComp<BiomeSelectionComponent>(worldChunk.Map, out var selection))
            return null;

        foreach (var biomeId in selection.Biomes)
        {
            var biome = GetBiomePrototype(biomeId);
            if (CheckBiomeValidity(worldChunk.Map, biome, worldChunk.Coordinates))
                return biome;
        }

        return null;
    }
}
