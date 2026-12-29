using Content.Shared.Store.Components;

// ReSharper disable once CheckNamespace
namespace Content.Server.Store.Systems;

public sealed partial class StoreSystem
{
    protected override void UpdateRiftListing(Entity<StoreComponent> store) =>
        _revSupplyRift.CheckRiftDestroyedAndUpdateListing(store);

    private void OnRefundEntityDeleted(Entity<StoreComponent> ent, ref RefundEntityDeletedEvent args) =>
        ent.Comp.BoughtEntities.Remove(args.Uid);
}
