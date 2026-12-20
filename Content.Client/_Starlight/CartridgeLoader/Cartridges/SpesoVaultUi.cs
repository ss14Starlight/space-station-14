using Content.Client.UserInterface.Fragments;
using Content.Shared.CartridgeLoader;
using Content.Shared._Starlight.CartridgeLoader.Cartridges;
using Robust.Client.UserInterface;

namespace Content.Client._Starlight.CartridgeLoader.Cartridges;

public sealed partial class SpesoVaultUi : UIFragment
{
    private SpesoVaultUiFragment? _fragment;

    /// <summary>
    /// Gets the current wallet fragment attached by the cartridge loader.
    /// </summary>
    public override Control GetUIFragmentRoot()
        => _fragment!;

    /// <summary>
    /// Creates and wires the wallet fragment when it is first attached or after a prior fragment was disposed.
    /// </summary>
    public override void Setup(BoundUserInterface userInterface, EntityUid? fragmentOwner)
    {
        if (_fragment is { Disposed: false })
            return;

        _fragment = new SpesoVaultUiFragment();
        _fragment.OnWithdraw += amount => SendMessage(SpesoVaultUiAction.Withdraw, amount, null, userInterface);
        _fragment.OnTransfer += (recipient, amount) =>
            SendMessage(SpesoVaultUiAction.Transfer, amount, recipient, userInterface);
    }

    /// <summary>
    /// Updates the fragment when the PDA user interface receives wallet state.
    /// </summary>
    public override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is SpesoVaultUiState vaultState)
            _fragment?.UpdateState(vaultState);
    }

    private static void SendMessage(
        SpesoVaultUiAction action,
        long amount,
        uint? recipient,
        BoundUserInterface userInterface)
    {
        var eventMessage = new SpesoVaultUiMessageEvent(action, amount, recipient);
        userInterface.SendMessage(new CartridgeUiMessage(eventMessage));
    }
}
