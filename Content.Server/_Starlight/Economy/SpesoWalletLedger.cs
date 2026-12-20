using Content.Shared._Starlight.CartridgeLoader.Cartridges;

namespace Content.Server._Starlight.Economy;

public sealed partial class SpesoWalletLedger
{
    public const int MaxTransactionsPerAccount = 50;

    private sealed class Account
    {
        public long Balance;
        public readonly List<SpesoVaultLogEntry> Transactions = new();
    }

    private readonly Dictionary<uint, Account> _accounts = new();

    public long GetBalance(uint nanoChatNumber)
        => _accounts.TryGetValue(nanoChatNumber, out var account) ? account.Balance : 0;

    public void SetBalance(uint nanoChatNumber, long balance)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(balance);

        GetOrCreateAccount(nanoChatNumber).Balance = balance;
    }

    public List<SpesoVaultLogEntry> GetTransactions(uint nanoChatNumber)
        => _accounts.TryGetValue(nanoChatNumber, out var account) ? [.. account.Transactions] : [];

    public void AddTransaction(uint nanoChatNumber, SpesoVaultLogEntry transaction)
    {
        var transactions = GetOrCreateAccount(nanoChatNumber).Transactions;
        transactions.Insert(0, transaction);

        if (transactions.Count > MaxTransactionsPerAccount)
            transactions.RemoveAt(transactions.Count - 1);
    }

    public void Clear()
        => _accounts.Clear();

    private Account GetOrCreateAccount(uint nanoChatNumber)
    {
        if (_accounts.TryGetValue(nanoChatNumber, out var account))
            return account;

        account = new Account();
        _accounts.Add(nanoChatNumber, account);
        return account;
    }
}
