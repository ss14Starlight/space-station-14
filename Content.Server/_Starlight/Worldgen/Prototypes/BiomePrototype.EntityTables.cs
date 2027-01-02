using Content.Shared.EntityTable;
using Robust.Shared.Prototypes;

// ReSharper disable CheckNamespace
namespace Content.Server.Worldgen.Prototypes;

public sealed partial class BiomePrototype
{
    /// <summary>
    /// Table spawned after debris population. Null disables debris-level spawns.
    /// </summary>
    [DataField("debrisEntityTable")]
    public ProtoId<EntityTablePrototype>? DebrisEntityTable;

    /// <summary>
    /// Table spawned when a chunk loads. Null disables chunk-level spawns.
    /// </summary>
    [DataField("chunkEntityTable")]
    public ProtoId<EntityTablePrototype>? ChunkEntityTable;
}
