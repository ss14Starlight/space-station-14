using Content.Shared.EntityTable;
using Robust.Shared.Prototypes;

// ReSharper disable CheckNamespace
namespace Content.Server.Worldgen.Prototypes;

public sealed partial class BiomePrototype
{
    [DataField("debrisEntityTable")]
    public ProtoId<EntityTablePrototype>? DebrisEntityTable;

    [DataField("chunkEntityTable")]
    public ProtoId<EntityTablePrototype>? ChunkEntityTable;
}
