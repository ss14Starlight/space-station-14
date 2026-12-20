// ReSharper disable CheckNamespace
using Content.Shared._Starlight.CartridgeLoader.Cartridges;
using Robust.Client.UserInterface;

namespace Content.Client.CartridgeLoader;

public abstract partial class CartridgeLoaderBoundUserInterface
{
    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is SpesoVaultUiStateUpdateMessage walletState)
            _activeCartridgeUI?.UpdateState(walletState.State);
    }
}
