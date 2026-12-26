using Content.Shared.PDA.Ringer;
using Content.Shared.Store.Components;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Store;

public abstract partial class SharedStoreSystem
{
    protected virtual void UpdateRiftListing(Entity<StoreComponent> store)
    {
    }

    private bool RemoteHasRinger(EntityUid store)
    {
        var query = EntityQueryEnumerator<RemoteStoreComponent, RingerUplinkComponent>();
        while (query.MoveNext(out _, out var remote, out _))
        {
            if (remote.Store == store)
                return true;
        }

        return false;
    }
}
