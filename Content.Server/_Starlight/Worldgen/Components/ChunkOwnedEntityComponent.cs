using Content.Server.Worldgen.Systems;

// ReSharper disable CheckNamespace
namespace Content.Server.Worldgen.Components;

[RegisterComponent]
[Access(typeof(ChunkOwnedEntitySystem))]
public sealed partial class ChunkOwnedEntityComponent : Component
{
    /// <summary>
    /// Assigned by the tracking system and may remain unset until the queued ownership update runs.
    /// </summary>
    [DataField]
    public EntityUid OwningChunk;
}
