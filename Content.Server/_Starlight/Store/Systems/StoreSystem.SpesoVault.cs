using Content.Server._Starlight.Economy;
using Content.Shared.Access.Components;
using Content.Shared._Starlight.Store;
using Content.Shared._Starlight.Economy;
using Content.Shared.PDA;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Robust.Shared.Containers;
using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Content.Server.Store.Systems;

public sealed partial class StoreSystem
{
    [Dependency] private SpesoWalletSystem _spesoWallet = default!;

    [SubscribeLocalEvent]
    private void OnSpesoWalletChanged(ref SpesoWalletBalanceChangedEvent args)
        => UpdateOpenSpesoStoreBalances();

    [SubscribeLocalEvent]
    private void OnPdaEnteredContainer(Entity<PdaComponent> pda, ref EntGotInsertedIntoContainerMessage args)
    {
        if (args.Entity == pda.Owner)
            UpdateOpenSpesoStoreBalances();
    }

    [SubscribeLocalEvent]
    private void OnPdaRemovedFromContainer(Entity<PdaComponent> pda, ref EntGotRemovedFromContainerMessage args)
    {
        if (args.Entity == pda.Owner)
            UpdateOpenSpesoStoreBalances();
    }

    [SubscribeLocalEvent]
    private void OnPdaIdInserted(Entity<IdCardComponent> idCard, ref EntGotInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == PdaComponent.PdaIdSlotId
            && HasComp<PdaComponent>(args.Container.Owner))
            UpdateOpenSpesoStoreBalances();
    }

    [SubscribeLocalEvent]
    private void OnPdaIdRemoved(Entity<IdCardComponent> idCard, ref EntGotRemovedFromContainerMessage args)
    {
        if (args.Container.ID == PdaComponent.PdaIdSlotId
            && HasComp<PdaComponent>(args.Container.Owner))
            UpdateOpenSpesoStoreBalances();
    }

    private void UpdateOpenSpesoStoreBalances()
    {
        var stores = EntityQueryEnumerator<StoreComponent>();
        while (stores.MoveNext(out var storeUid, out var store))
            if (store.CurrencyWhitelist.Contains(SpesoVaultStoreCurrency.Id))
                UpdateSpesoWalletBalancesForOpenUis(storeUid);
    }

    [SubscribeLocalEvent]
    private void OnStoreUiOpened(Entity<StoreComponent> store, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey.Equals(StoreUiKey.Key))
            UpdateSpesoWalletBalancesForOpenUis(store.Owner);
    }

    [SubscribeLocalEvent]
    private void OnRemoteStoreUiOpened(Entity<RemoteStoreComponent> remote, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey.Equals(StoreUiKey.Key) && remote.Comp.Store is { } store)
            UpdateSpesoWalletBalancesForOpenUis(store);
    }

    private void UpdateSpesoWalletBalancesForOpenUis(EntityUid store)
    {
        if (!TryComp<StoreComponent>(store, out var component)
            || !component.CurrencyWhitelist.Contains(SpesoVaultStoreCurrency.Id))
            return;

        SendSpesoWalletBalanceToOpenActors(store);

        var remotes = EntityQueryEnumerator<RemoteStoreComponent, UserInterfaceComponent>();
        while (remotes.MoveNext(out var uid, out var remote, out _))
            if (remote.Store == store)
                SendSpesoWalletBalanceToOpenActors(uid);
    }

    private void SendSpesoWalletBalanceToOpenActors(EntityUid uiUid)
    {
        if (!TryComp<UserInterfaceComponent>(uiUid, out var ui))
            return;

        var actors = EntityQueryEnumerator<ActorComponent>();
        while (actors.MoveNext(out var actor, out _))
        {
            if (!_ui.IsUiOpen((uiUid, ui), StoreUiKey.Key, actor))
                continue;

            var balance = _spesoWallet.TryGetBalanceForHolder(actor, out _, out var amount, out _)
                ? amount
                : 0;
            _ui.ServerSendUiMessage(
                (uiUid, ui),
                StoreUiKey.Key,
                new SpesoVaultStoreBalanceUpdateMessage(balance),
                actor);
        }
    }
}
