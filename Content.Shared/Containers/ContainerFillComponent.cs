using Robust.Shared.Prototypes;

namespace Content.Shared.Containers;

/// <summary>
///     Component for spawning entity prototypes into containers on map init.
/// </summary>
/// <remarks>
///     Unlike <c>StorageFillComponent</c> this is deterministic and supports arbitrary containers. While this
///     could maybe be merged with that component, it would require significant changes to <see
///     cref="EntitySpawnCollection.GetSpawns"/>, which is also used by several other systems.
/// </remarks>
// Starlight-edit: StorageFillComponent is disabled (fully migrated), cref in the remarks above replaced with plain text
[RegisterComponent]
public sealed partial class ContainerFillComponent : Component
{
    [DataField(required: true)]
    public Dictionary<string, List<EntProtoId>> Containers = new();

    /// <summary>
    ///     If true, entities spawned via the construction system will not have entities spawned into containers managed
    ///     by the construction system.
    /// </summary>
    [DataField]
    public bool IgnoreConstructionSpawn = true;
}
