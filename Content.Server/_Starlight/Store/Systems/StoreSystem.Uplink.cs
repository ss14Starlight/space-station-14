using Content.Server.GameTicking.Rules;
using Content.Shared.Store.Components;

// ReSharper disable once CheckNamespace
namespace Content.Server.Store.Systems;

public sealed partial class StoreSystem
{
    /// <summary>
    /// Updates all USSP uplink UIs to ensure they show the latest stock counts and last purchaser information.
    /// </summary>
    public void UpdateAllUSSPUplinkUIs()
    {
        foreach (var uid in EntityManager.System<RevolutionaryRuleSystem>().EnumerateHeadStores())
        {
            if (!TryComp<StoreComponent>(uid, out var storeComp))
                continue;

            var buyer = storeComp.AccountOwner ?? uid;
            UpdateUserInterface(buyer, uid, storeComp);
        }
    }

    /// <summary>
    /// Purchased radios and implanter contents are windows onto the store that sold them.
    /// </summary>
    private void LinkPurchasedRemotes(EntityUid store, EntityUid product)
    {
        if (TryComp<RemoteStoreComponent>(product, out var remote))
            SetRemoteStore(product, store);

        if (!TryComp(product, out TransformComponent? xform))
            return;

        var children = xform.ChildEnumerator;
        while (children.MoveNext(out var child))
            LinkPurchasedRemotes(store, child);
    }
}
