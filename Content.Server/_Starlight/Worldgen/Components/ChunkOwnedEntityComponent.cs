using Content.Server.Worldgen.Systems;

// ReSharper disable CheckNamespace
namespace Content.Server.Worldgen.Components;

[RegisterComponent]
[Access(typeof(ChunkOwnedEntitySystem))]
public sealed partial class ChunkOwnedEntityComponent : Component
{
    [DataField]
    public EntityUid OwningChunk;
}
