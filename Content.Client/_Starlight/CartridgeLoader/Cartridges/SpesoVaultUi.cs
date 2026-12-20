using Content.Client.UserInterface.Fragments;
using Content.Shared.CartridgeLoader;
using Content.Shared._Starlight.CartridgeLoader.Cartridges;
using Robust.Client.UserInterface;

namespace Content.Client._Starlight.CartridgeLoader.Cartridges;

public sealed partial class SpesoVaultUi : UIFragment
{
    private SpesoVaultUiFragment? _fragment;

    public override Control GetUIFragmentRoot()
        => _fragment!;

    public override void Setup(BoundUserInterface userInterface, EntityUid? fragmentOwner)
    {
        _fragment = new SpesoVaultUiFragment();
        _fragment.OnWithdraw += amount => SendMessage(SpesoVaultUiAction.Withdraw, amount, null, userInterface);
        _fragment.OnTransfer += (recipient, amount) =>
            SendMessage(SpesoVaultUiAction.Transfer, amount, recipient, userInterface);
    }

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
