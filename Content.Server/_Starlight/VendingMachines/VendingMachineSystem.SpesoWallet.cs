using Content.Shared._Starlight.Economy;
using Content.Shared.VendingMachines;
using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Content.Server.VendingMachines;

public sealed partial class VendingMachineSystem
{
    [SubscribeLocalEvent]
    private void OnSpesoWalletChanged(ref SpesoWalletBalanceChangedEvent args)
    {
        var machines = EntityQueryEnumerator<VendingMachineComponent, UserInterfaceComponent>();
        while (machines.MoveNext(out var uid, out var component, out var ui))
        {
            if (!component.ShowPrices)
                continue;

            var actors = EntityQueryEnumerator<ActorComponent>();
            while (actors.MoveNext(out var actor, out _))
            {
                if (!UISystem.IsUiOpen((uid, ui), VendingMachineUiKey.Key, actor))
                    continue;

                if (_spesoWallet.TryGetBalanceForHolder(actor, out var number, out var balance, out _)
                    && number == args.NanoChatNumber)
                    SendBalanceUpdate(uid, actor, balance);
            }
        }
    }
}
