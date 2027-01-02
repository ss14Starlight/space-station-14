using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Materials;
using Content.Shared.Storage.Components;
using Content.Shared.Whitelist;
using Robust.Shared.Physics.Components;
using Robust.Shared.Timing;

namespace Content.Shared.Storage.EntitySystems;

/// <summary>
/// <see cref="MagnetPickupComponent"/>
/// </summary>
public sealed partial class MagnetPickupSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedStorageSystem _storage = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSystem = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    [Dependency] private EntityQuery<PhysicsComponent> _physicsQuery = default!;

    private static readonly TimeSpan ScanDelay = TimeSpan.FromSeconds(1);

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MagnetPickupComponent, MapInitEvent>(OnMagnetMapInit);
    }

    private void OnMagnetMapInit(EntityUid uid, MagnetPickupComponent component, MapInitEvent args) => component.NextScan = _timing.CurTime;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var currentTime = _timing.CurTime;

        var query = EntityQueryEnumerator<MagnetPickupComponent, TransformComponent, MetaDataComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform, out var meta))
        {
            if (comp.NextScan > currentTime)
                continue;

            comp.NextScan += ScanDelay;
            Dirty(uid, comp);

            var parentUid = xform.ParentUid;

            if (comp.RequireActiveHand && (!_hands.TryGetActiveItem(parentUid, out var activeItem) || activeItem != uid))
                continue;

            if (comp.SlotFlags != null)
            {
                // Starlight allows loose bags and material containers to collect items.
                if (_inventory.TryGetContainingSlot((uid, xform, meta), out var slotDef) // Starlight
                    ? (slotDef.SlotFlags & comp.SlotFlags) == 0x0 // Starlight
                    : comp.RequiresEquipping) // Starlight
                    continue;
            }

            // Starlight start
            if (TryComp<StorageComponent>(uid, out var storage))
                ProcessStoragePickup(uid, comp, xform, storage);
            else if (TryComp<MaterialStorageComponent>(uid, out var materialStorage))
                ProcessMaterialPickup(uid, comp, xform, materialStorage);
            // Starlight end
        }
    }
}
