// Starlight-start
// StorageFill is deprecated upstream. Starlight has fully migrated every prototype to
// EntityTableContainerFill (or ContainerFill), so the component is disabled here.
// Any prototype that still uses "type: StorageFill" will now fail to load as an unknown component.
// Use EntityTableContainerFill instead.
/*
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.GameStates;

namespace Content.Shared.Storage.Components;

// Don't remove before December 2026.
// A lot of forks still use this for their prototypes.
[Obsolete("Use ContainerFillComponent or EntityTableContainerFillComponent instead")]
[RegisterComponent, NetworkedComponent, Access(typeof(SharedStorageSystem))]
public sealed partial class StorageFillComponent : Component
{
    [DataField("contents")] public List<EntitySpawnEntry> Contents = new();
}
*/
// Starlight-end
