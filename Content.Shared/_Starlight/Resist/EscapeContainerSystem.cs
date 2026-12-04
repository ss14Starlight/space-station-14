using System.Linq;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Storage;
using Content.Shared.Storage.Components;
using Content.Shared.Tag;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Resist;

public sealed partial class EscapeContainerSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private TagSystem _tag = default!;

    public static readonly ProtoId<TagPrototype> PersonnelStorageTag = "PersonnelStorage";

    public bool CanEscapeFrom(EntityUid uid, BaseContainer container)
    {
        var owner = container.Owner;

        return _hands.IsHolding(owner, uid, out _)
            || (TryComp<StorageComponent>(owner, out var storage) && storage.Container == container)
            || (TryComp<InventoryComponent>(owner, out var inventory) && inventory.Containers.Any(slot => slot == container))
            || HasComp<SecretStashComponent>(owner)
            || IsPersonnelStorage(container);
    }

    public bool IsTrappedAfterEscape(EntityUid uid, BaseContainer container)
        => IsPersonnelStorage(container) || !CanEscapeFrom(uid, container);

    public bool IsPersonnelStorage(BaseContainer container)
        => _tag.HasTag(container.Owner, PersonnelStorageTag);
}
