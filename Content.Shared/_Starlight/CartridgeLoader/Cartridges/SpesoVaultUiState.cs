using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.CartridgeLoader.Cartridges;

[Serializable, NetSerializable]
public sealed class SpesoVaultUiState(
    uint? nanoChatNumber,
    long balance,
    List<SpesoVaultLogEntry> transactions,
    string? message = null,
    bool isError = false)
    : BoundUserInterfaceState
{
    public readonly uint? NanoChatNumber = nanoChatNumber;
    public readonly long Balance = balance;
    public readonly List<SpesoVaultLogEntry> Transactions = transactions;
    public readonly string? Message = message;
    public readonly bool IsError = isError;
}

[Serializable, NetSerializable]
public sealed class SpesoVaultLogEntry(
    SpesoVaultLogEntryType type,
    long amount,
    long fee,
    long balanceChange,
    long balanceAfter,
    uint? otherNanoChatNumber,
    string actorName,
    string details,
    TimeSpan timestamp)
{
    public readonly SpesoVaultLogEntryType Type = type;
    public readonly long Amount = amount;
    public readonly long Fee = fee;
    public readonly long BalanceChange = balanceChange;
    public readonly long BalanceAfter = balanceAfter;
    public readonly uint? OtherNanoChatNumber = otherNanoChatNumber;
    public readonly string ActorName = actorName;
    public readonly string Details = details;
    public readonly TimeSpan Timestamp = timestamp;
}

[Serializable, NetSerializable]
public enum SpesoVaultLogEntryType : byte
{
    Deposit,
    Withdrawal,
    TransferSent,
    TransferReceived,
    Purchase,
    Refund,
    CreditConversion,
    Salary,
}
