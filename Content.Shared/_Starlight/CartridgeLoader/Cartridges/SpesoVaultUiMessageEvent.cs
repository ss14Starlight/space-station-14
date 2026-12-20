using Content.Shared.CartridgeLoader;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.CartridgeLoader.Cartridges;

[Serializable, NetSerializable]
public sealed class SpesoVaultUiMessageEvent(SpesoVaultUiAction action, long amount, uint? recipientNumber = null): CartridgeMessageEvent
{
    public readonly SpesoVaultUiAction Action = action;
    public readonly long Amount = amount;
    public readonly uint? RecipientNumber = recipientNumber;
}

[Serializable, NetSerializable]
public sealed class SpesoVaultUiStateUpdateMessage(SpesoVaultUiState state) : BoundUserInterfaceMessage
{
    public readonly SpesoVaultUiState State = state;
}

[Serializable, NetSerializable]
public enum SpesoVaultUiAction : byte
{
    Withdraw,
    Transfer,
}
