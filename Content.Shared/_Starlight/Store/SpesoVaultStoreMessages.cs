using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Store;

[Serializable, NetSerializable]
public sealed class SpesoVaultStoreBalanceUpdateMessage(long balance) : BoundUserInterfaceMessage
{
    public readonly long Balance = balance;
}
