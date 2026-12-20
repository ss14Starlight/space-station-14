using Content.Shared._CD.NanoChat;
using Content.Shared._Starlight.CartridgeLoader.Cartridges;
using Content.Shared._Starlight.Economy;
using Content.Shared._Starlight.Store;
using Content.Shared.GameTicking;
using Content.Shared.IdentityManagement;
using Content.Shared.PDA;
using Content.Shared.Store;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.Economy;

public sealed partial class SpesoWalletSystem : EntitySystem
{
    public static readonly ProtoId<CurrencyPrototype> StoreCurrency = SpesoVaultStoreCurrency.Id;

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedNanoChatSystem _nanoChat = default!;

    private readonly SpesoWalletLedger _ledger = new();

    [SubscribeLocalEvent]
    private void OnRoundRestartCleanup(RoundRestartCleanupEvent ev)
        => _ledger.Clear();

    public long GetBalance(uint nanoChatNumber)
        => _ledger.GetBalance(nanoChatNumber);

    public List<SpesoVaultLogEntry> GetTransactions(uint nanoChatNumber)
        => _ledger.GetTransactions(nanoChatNumber);

    public void SetBalance(uint nanoChatNumber, long balance)
        => _ledger.SetBalance(nanoChatNumber, balance);

    public void AddTransaction(uint nanoChatNumber, SpesoVaultLogEntry transaction)
        => _ledger.AddTransaction(nanoChatNumber, transaction);

    public void NotifyBalanceChanged(uint nanoChatNumber)
    {
        var ev = new SpesoWalletBalanceChangedEvent(nanoChatNumber);
        RaiseLocalEvent(ref ev);
    }

    public bool TryGetWalletForHolder(EntityUid holder, out uint nanoChatNumber, out EntityUid pdaUid)
    {
        nanoChatNumber = default;
        pdaUid = default;
        var found = false;
        var query = EntityQueryEnumerator<PdaComponent>();
        while (query.MoveNext(out var candidatePda, out var pda))
        {
            if (!TryGetWalletForPda((candidatePda, pda), holder, out var number))
                continue;

            if (found && nanoChatNumber != number)
                return false;

            found = true;
            nanoChatNumber = number;
            pdaUid = candidatePda;
        }

        return found;
    }

    public bool TryGetWalletForPda(Entity<PdaComponent?> pda, EntityUid holder, out uint nanoChatNumber)
    {
        nanoChatNumber = default;
        if (!Resolve(pda, ref pda.Comp)
            || pda.Comp.ContainedId is not { } cardUid
            || !TryComp<NanoChatCardComponent>(cardUid, out var card)
            || card.Number is not { } number
            || _nanoChat.GetPdaHolder((cardUid, card)) != holder)
            return false;

        nanoChatNumber = number;
        return true;
    }

    public bool TryGetBalanceForHolder(EntityUid holder, out uint nanoChatNumber, out long balance,
        out EntityUid pdaUid)
    {
        if (!TryGetWalletForHolder(holder, out nanoChatNumber, out pdaUid))
        {
            balance = 0;
            return false;
        }

        balance = GetBalance(nanoChatNumber);
        return true;
    }

    public bool TrySpend(
        uint nanoChatNumber,
        long amount,
        string actorName,
        string details,
        out long balanceAfter)
    {
        if (!SpesoVaultTransactionMath.TryCalculateWithdrawal(
            GetBalance(nanoChatNumber),
            amount,
            out balanceAfter))
            return false;

        _ledger.SetBalance(nanoChatNumber, balanceAfter);
        _ledger.AddTransaction(
            nanoChatNumber,
            new SpesoVaultLogEntry(
                SpesoVaultLogEntryType.Purchase,
                amount,
                0,
                -amount,
                balanceAfter,
                null,
                actorName,
                details,
                _timing.CurTime));
        NotifyBalanceChanged(nanoChatNumber);
        return true;
    }

    public bool TrySpendForHolder(
        EntityUid holder,
        long amount,
        string details,
        out uint nanoChatNumber,
        out long balanceAfter)
    {
        if (TryGetWalletForHolder(holder, out nanoChatNumber, out _))
            return TrySpend(
                nanoChatNumber,
                amount,
                Identity.Name(holder, EntityManager),
                details,
                out balanceAfter);
        balanceAfter = 0;
        return false;

    }

    public bool TryCredit(
        uint nanoChatNumber,
        long amount,
        string actorName,
        string details,
        out long balanceAfter,
        SpesoVaultLogEntryType transactionType = SpesoVaultLogEntryType.Refund)
    {
        balanceAfter = 0;
        var balance = GetBalance(nanoChatNumber);
        if (amount <= 0 || balance > long.MaxValue - amount)
            return false;

        balanceAfter = balance + amount;
        _ledger.SetBalance(nanoChatNumber, balanceAfter);
        _ledger.AddTransaction(
            nanoChatNumber,
            new SpesoVaultLogEntry(
                transactionType,
                amount,
                0,
                amount,
                balanceAfter,
                null,
                actorName,
                details,
                _timing.CurTime));
        NotifyBalanceChanged(nanoChatNumber);
        return true;
    }

    public bool TryConvertCredits(
        uint nanoChatNumber,
        long amount,
        string actorName,
        string source,
        Func<bool> consumeSource,
        out long balanceAfter)
    {
        var balance = GetBalance(nanoChatNumber);
        if (!SpesoVaultTransactionMath.TryCalculateCreditConversion(balance, amount, out balanceAfter)
            || !consumeSource())
        {
            balanceAfter = 0;
            return false;
        }

        _ledger.SetBalance(nanoChatNumber, balanceAfter);
        _ledger.AddTransaction(
            nanoChatNumber,
            new SpesoVaultLogEntry(
                SpesoVaultLogEntryType.CreditConversion,
                amount,
                0,
                amount,
                balanceAfter,
                null,
                actorName,
                source,
                _timing.CurTime));
        NotifyBalanceChanged(nanoChatNumber);
        return true;
    }

    public bool TryCreditForHolder(
        EntityUid holder,
        long amount,
        string details,
        out uint nanoChatNumber,
        out long balanceAfter)
    {
        if (TryGetWalletForHolder(holder, out nanoChatNumber, out _))
            return TryCredit(nanoChatNumber, amount, Identity.Name(holder, EntityManager), details, out balanceAfter);
        balanceAfter = 0;
        return false;

    }
}
