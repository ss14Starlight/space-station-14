using Content.Server.Worldgen.Systems;

// ReSharper disable CheckNamespace
namespace Content.Server.Worldgen.Systems.Debris;

public sealed partial class SimpleFloorPlanPopulatorSystem
{
    [Dependency] private ChunkOwnedEntitySystem _chunkOwnedEntitySystem = default!;
}
