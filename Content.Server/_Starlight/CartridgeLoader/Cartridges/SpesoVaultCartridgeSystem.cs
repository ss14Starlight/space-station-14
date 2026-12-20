using Content.Server.CartridgeLoader;
using Content.Server.Hands.Systems;
using Content.Server.Popups;
using Content.Server.Stack;
using Content.Server._Starlight.Economy;
using Content.Shared._CD.NanoChat;
using Content.Shared._Starlight.CartridgeLoader.Cartridges;
using Content.Shared._Starlight.Economy;
using Content.Shared.Administration.Logs;
using Content.Shared.CartridgeLoader;
using Content.Shared.Cargo.Components;
using Content.Shared.Database;
using Content.Shared.Hands.Components;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.PDA;
using Content.Shared.Stacks;
using Content.Shared._Starlight.Economy.Atm;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.CartridgeLoader.Cartridges;

public sealed partial class SpesoVaultCartridgeSystem : EntitySystem
{
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private SpesoWalletSystem _wallet = default!;
    [Dependency] private SharedNanoChatSystem _nanoChat = default!;
    [Dependency] private SharedAudioSystem _audioSystem = default!;
    [Dependency] private PopupSystem _popupSystem = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private UserInterfaceSystem _userInterface = default!;
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly EntProtoId<StackComponent> _spaceCashPrototype = "SpaceCash";
    private static readonly ProtoId<StackPrototype> _spesoStackType = "Credit";
    private static readonly ProtoId<StackPrototype> _ntCreditStackType = "NTCredit";

    private static readonly SoundSpecifier _atmDepositSound =
        new SoundPathSpecifier(ATMComponent.DefaultDepositSoundPath);

    private static readonly SoundSpecifier _atmWithdrawSound =
        new SoundPathSpecifier(ATMComponent.DefaultWithdrawSoundPath);

    [SubscribeLocalEvent]
    private void OnWalletBalanceChanged(ref SpesoWalletBalanceChangedEvent args)
        => RefreshOpenWalletUis(args.NanoChatNumber);

    public void RefreshActiveWalletUi(EntityUid loader)
    {
        if (!TryComp<CartridgeLoaderComponent>(loader, out var cartridgeLoader)
            || cartridgeLoader.ActiveProgram is not { } activeProgram
            || !HasComp<SpesoVaultCartridgeComponent>(activeProgram))
            return;

        var state = TryGetNanoChatNumber(loader, out var number)
            ? CreateUiState(number)
            : CreateUiState(null);
        if (!TryComp<UserInterfaceComponent>(loader, out var ui))
            return;

        var actors = EntityQueryEnumerator<ActorComponent>();
        while (actors.MoveNext(out var actor, out _))
        {
            if (!_userInterface.IsUiOpen((loader, ui), cartridgeLoader.UiKey, actor))
                continue;

            _userInterface.ServerSendUiMessage(
                (loader, ui),
                cartridgeLoader.UiKey,
                new SpesoVaultUiStateUpdateMessage(state),
                actor);
        }
    }

    [SubscribeLocalEvent]
    private void OnCashUsedOnPda(EntityUid uid, CartridgeLoaderComponent component, ref InteractUsingEvent args)
    {
        if (args.Handled || !HasComp<PdaComponent>(uid))
            return;

        var isCreditCash = TryGetCreditCash(args.Used, out var cashStack);
        if (!isCreditCash && !TryGetSpesoCash(args.Used, out cashStack))
            return;

        args.Handled = true;

        if (!_cartridgeLoader.TryGetProgram<SpesoVaultCartridgeComponent>(
            uid,
            out var programUid,
            installedOnly: true,
            loader: component))
        {
            _popupSystem.PopupEntity(Loc.GetString("spesovault-error-cartridge-required"), uid, args.User);
            return;
        }

        var program = programUid!.Value;
        if (cashStack.Unlimited || cashStack.Count <= 0)
        {
            ShowDepositResult(
                uid,
                component,
                program,
                args.User,
                null,
                Loc.GetString("spesovault-error-invalid-cash"),
                true);
            return;
        }

        if (!TryGetNanoChatNumber(uid, out var number))
        {
            ShowDepositResult(
                uid,
                component,
                program,
                args.User,
                null,
                Loc.GetString("spesovault-error-no-id"),
                true);
            return;
        }

        var amount = cashStack.Count;
        if (isCreditCash)
        {
            if (!SpesoVaultTransactionMath.TryCalculateCreditConversion(
                _wallet.GetBalance(number),
                amount,
                out _))
            {
                ShowDepositResult(
                    uid,
                    component,
                    program,
                    args.User,
                    number,
                    Loc.GetString("spesovault-error-balance-limit"),
                    true);
                return;
            }

            var conversionActorName = Identity.Name(args.User, EntityManager);
            var usedCash = args.Used;
            if (!_wallet.TryConvertCredits(
                number,
                amount,
                conversionActorName,
                Loc.GetString("spesovault-credit-source-ntcredit"),
                () => _stack.TryUse((usedCash, cashStack), amount),
                out var balanceAfter))
            {
                ShowDepositResult(
                    uid,
                    component,
                    program,
                    args.User,
                    number,
                    Loc.GetString("spesovault-error-insufficient-cash"),
                    true);
                return;
            }

            var conversionMessage = Loc.GetString(
                "spesovault-credit-deposit-success",
                ("amount", amount),
                ("balance", balanceAfter));
            _audioSystem.PlayPvs(_atmDepositSound, uid);
            _adminLogger.Add(
                LogType.Action,
                LogImpact.Medium,
                $"NanoChat #{number:D4} converted {amount} NTCredit to {amount} spesos 1:1 via SpesoVault");
            ShowDepositResult(uid, component, program, args.User, number, conversionMessage, false);
            return;
        }

        if (!SpesoVaultTransactionMath.TryCalculateDeposit(_wallet.GetBalance(number), amount, out var breakdown))
        {
            ShowDepositResult(
                uid,
                component,
                program,
                args.User,
                number,
                Loc.GetString("spesovault-error-balance-limit"),
                true);
            return;
        }

        if (!_stack.TryUse((args.Used, cashStack), amount))
        {
            ShowDepositResult(
                uid,
                component,
                program,
                args.User,
                number,
                Loc.GetString("spesovault-error-insufficient-cash"),
                true);
            return;
        }

        var actorName = Identity.Name(args.User, EntityManager);
        _wallet.SetBalance(number, breakdown.BalanceAfter);
        _wallet.AddTransaction(
            number,
            new SpesoVaultLogEntry(
                SpesoVaultLogEntryType.Deposit,
                breakdown.GrossAmount,
                breakdown.Fee,
                breakdown.CreditedAmount,
                breakdown.BalanceAfter,
                null,
                actorName,
                string.Empty,
                _timing.CurTime));
        _wallet.NotifyBalanceChanged(number);

        _audioSystem.PlayPvs(_atmDepositSound, uid);
        var message = Loc.GetString(
            "spesovault-deposit-success",
            ("gross", breakdown.GrossAmount),
            ("fee", breakdown.Fee),
            ("credited", breakdown.CreditedAmount),
            ("balance", breakdown.BalanceAfter));
        _adminLogger.Add(
            LogType.Action,
            LogImpact.Medium,
            $"NanoChat #{number:D4} deposited {breakdown.GrossAmount} spesos with a {breakdown.Fee} speso fee into SpesoVault");
        ShowDepositResult(uid, component, program, args.User, number, message, false);
    }

    [SubscribeLocalEvent]
    private void OnUiReady(Entity<SpesoVaultCartridgeComponent> ent, ref CartridgeUiReadyEvent args)
    {
        if (!TryGetNanoChatNumber(args.Loader, out var number))
        {
            UpdateUiState(args.Loader, null, Loc.GetString("spesovault-error-no-id"), true);
            return;
        }

        UpdateUiState(args.Loader, number);
    }

    [SubscribeLocalEvent]
    private void OnUiMessage(Entity<SpesoVaultCartridgeComponent> ent, ref CartridgeMessageEvent args)
    {
        if (args is not SpesoVaultUiMessageEvent message)
            return;

        var loader = GetEntity(args.LoaderUid);
        if (!TryGetNanoChatNumber(loader, out var number))
        {
            UpdateUiState(loader, null, Loc.GetString("spesovault-error-no-id"), true);
            return;
        }

        var actorName = Identity.Name(args.Actor, EntityManager);
        (string Message, bool IsError) result = message.Action switch
        {
            SpesoVaultUiAction.Withdraw => Withdraw(loader, args.Actor, number, message.Amount, actorName),
            SpesoVaultUiAction.Transfer => Transfer(number, message.RecipientNumber, message.Amount, actorName),
            _ => (Loc.GetString("spesovault-error-invalid-action"), true),
        };

        UpdateUiState(loader, number, result.Message, result.IsError);
    }

    private (string Message, bool IsError) Withdraw(
        EntityUid loader,
        EntityUid user,
        uint nanoChatNumber,
        long amount,
        string actorName)
    {
        if (amount is <= 0 or > int.MaxValue)
            return (Loc.GetString("spesovault-error-invalid-amount"), true);

        var stackMax = _stack.GetMaxCount(_spaceCashPrototype);
        if (amount > stackMax)
            return (Loc.GetString("spesovault-error-withdraw-too-large", ("maximum", stackMax)), true);

        if (!SpesoVaultTransactionMath.TryCalculateWithdrawal(_wallet.GetBalance(nanoChatNumber), amount,
            out var balanceAfter))
            return (Loc.GetString("spesovault-error-insufficient-balance"), true);

        var recipient = GetCashRecipient(loader, user);
        if (!TryComp<TransformComponent>(recipient, out var recipientTransform))
            return (Loc.GetString("spesovault-error-cash-unavailable"), true);

        var cash = SpawnAtPosition(_spaceCashPrototype, recipientTransform.Coordinates);
        var cashStack = EnsureComp<StackComponent>(cash);
        _stack.SetCount((cash, cashStack), (int)amount);
        _wallet.SetBalance(nanoChatNumber, balanceAfter);
        _wallet.AddTransaction(
            nanoChatNumber,
            new SpesoVaultLogEntry(
                SpesoVaultLogEntryType.Withdrawal,
                amount,
                0,
                -amount,
                balanceAfter,
                null,
                actorName,
                string.Empty,
                _timing.CurTime));
        _wallet.NotifyBalanceChanged(nanoChatNumber);

        _audioSystem.PlayPvs(_atmWithdrawSound, loader);
        var pickedUp = _hands.TryPickup(recipient, cash);
        _adminLogger.Add(
            LogType.Action,
            LogImpact.Medium,
            $"NanoChat #{nanoChatNumber:D4} withdrew {amount} spesos from SpesoVault");

        var message = pickedUp
            ? Loc.GetString("spesovault-withdraw-success", ("amount", amount), ("balance", balanceAfter))
            : Loc.GetString("spesovault-withdraw-success-dropped", ("amount", amount), ("balance", balanceAfter));
        return (message, false);
    }

    private (string Message, bool IsError) Transfer(
        uint senderNumber,
        uint? recipientNumber,
        long amount,
        string actorName)
    {
        if (amount <= 0)
            return (Loc.GetString("spesovault-error-invalid-amount"), true);

        if (recipientNumber is not { } recipient)
            return (Loc.GetString("spesovault-error-no-recipient"), true);

        if (senderNumber == recipient)
            return (Loc.GetString("spesovault-error-self-transfer"), true);

        if (!TryFindUniqueNanoChatCard(recipient, out var ambiguous))
        {
            var error = ambiguous
                ? "spesovault-error-ambiguous-recipient"
                : "spesovault-error-no-recipient";
            return (Loc.GetString(error), true);
        }

        var senderBalance = _wallet.GetBalance(senderNumber);
        var recipientBalance = _wallet.GetBalance(recipient);
        var fee = SpesoVaultTransactionMath.CalculateFee(amount);

        if (amount > long.MaxValue - fee)
            return (Loc.GetString("spesovault-error-invalid-amount"), true);

        var totalDebit = amount + fee;
        if (senderBalance < totalDebit)
            return (
                Loc.GetString(
                    "spesovault-error-insufficient-transfer-balance",
                    ("amount", amount),
                    ("fee", fee),
                    ("total", totalDebit),
                    ("balance", senderBalance)),
                true);

        if (recipientBalance > long.MaxValue - amount || !SpesoVaultTransactionMath.TryCalculateTransfer(
            senderBalance,
            recipientBalance,
            amount,
            out var breakdown))
            return (Loc.GetString("spesovault-error-balance-limit"), true);

        _wallet.SetBalance(senderNumber, breakdown.SenderBalanceAfter);
        _wallet.SetBalance(recipient, breakdown.RecipientBalanceAfter);
        _wallet.AddTransaction(
            senderNumber,
            new SpesoVaultLogEntry(
                SpesoVaultLogEntryType.TransferSent,
                breakdown.RecipientAmount,
                breakdown.Fee,
                -breakdown.TotalDebit,
                breakdown.SenderBalanceAfter,
                recipient,
                actorName,
                string.Empty,
                _timing.CurTime));
        _wallet.AddTransaction(
            recipient,
            new SpesoVaultLogEntry(
                SpesoVaultLogEntryType.TransferReceived,
                breakdown.RecipientAmount,
                breakdown.Fee,
                breakdown.RecipientAmount,
                breakdown.RecipientBalanceAfter,
                senderNumber,
                actorName,
                string.Empty,
                _timing.CurTime));
        _wallet.NotifyBalanceChanged(senderNumber);
        _wallet.NotifyBalanceChanged(recipient);
        _adminLogger.Add(
            LogType.Action,
            LogImpact.Medium,
            $"NanoChat #{senderNumber:D4} sent {breakdown.RecipientAmount} spesos to NanoChat #{recipient:D4} and paid a {breakdown.Fee} speso fee via SpesoVault");

        return (
            Loc.GetString(
                "spesovault-transfer-success",
                ("amount", breakdown.RecipientAmount),
                ("fee", breakdown.Fee),
                ("total", breakdown.TotalDebit),
                ("recipient", recipient.ToString("D4"))),
            false);
    }

    private bool TryGetNanoChatNumber(EntityUid loader, out uint number)
    {
        number = default;

        if (!TryGetNanoChatCard(loader, out _, out var card) || card.Number is not { } cardNumber)
            return false;

        number = cardNumber;
        return true;
    }

    private bool TryGetNanoChatCard(
        EntityUid loader,
        out EntityUid cardUid,
        out NanoChatCardComponent card)
    {
        cardUid = default;
        card = default!;

        if (!TryComp<PdaComponent>(loader, out var pda)
            || pda.ContainedId is not { } containedId
            || !TryComp<NanoChatCardComponent>(containedId, out var nanoChatCard))
            return false;

        cardUid = containedId;
        card = nanoChatCard;
        return true;
    }

    private EntityUid GetCashRecipient(EntityUid loader, EntityUid user)
    {
        if (HasComp<HandsComponent>(user))
            return user;

        if (TryGetNanoChatCard(loader, out var cardUid, out var card)
            && _nanoChat.GetPdaHolder((cardUid, card)) is { } holder
            && HasComp<HandsComponent>(holder))
            return holder;

        if (TryComp<PdaComponent>(loader, out var pda)
            && pda.PdaOwner is { } pdaOwner
            && HasComp<HandsComponent>(pdaOwner))
            return pdaOwner;

        return user;
    }

    private bool TryFindUniqueNanoChatCard(uint number, out bool ambiguous)
    {
        EntityUid? found = null;
        ambiguous = false;

        var query = EntityQueryEnumerator<NanoChatCardComponent>();
        while (query.MoveNext(out var uid, out var card))
        {
            if (card.Number != number)
                continue;

            if (found.HasValue)
            {
                ambiguous = true;
                return false;
            }

            found = uid;
        }

        return found.HasValue;
    }

    private bool TryGetSpesoCash(EntityUid cashUid, out StackComponent cashStack)
    {
        if (!TryComp<StackComponent>(cashUid, out var stack)
            || stack.StackTypeId != _spesoStackType
            || !HasComp<CashComponent>(cashUid))
        {
            cashStack = default!;
            return false;
        }

        cashStack = stack;
        return true;
    }

    private bool TryGetCreditCash(EntityUid cashUid, out StackComponent cashStack)
    {
        if (!TryComp<StackComponent>(cashUid, out var stack)
            || stack.StackTypeId != _ntCreditStackType
            || !HasComp<NTCashComponent>(cashUid))
        {
            cashStack = default!;
            return false;
        }

        cashStack = stack;
        return true;
    }

    private void ShowDepositResult(
        EntityUid loaderUid,
        CartridgeLoaderComponent loader,
        EntityUid program,
        EntityUid user,
        uint? nanoChatNumber,
        string message,
        bool isError)
    {
        if (loader.ActiveProgram == program
            && _userInterface.IsUiOpen(loaderUid, loader.UiKey, user))
            UpdateUiState(loaderUid, nanoChatNumber, message, isError);
        else
            _popupSystem.PopupEntity(message, loaderUid, user);
    }

    private void RefreshOpenWalletUis(uint nanoChatNumber)
    {
        var query = EntityQueryEnumerator<SpesoVaultCartridgeComponent, CartridgeComponent>();
        while (query.MoveNext(out var cartridgeUid, out _, out var cartridge))
        {
            if (cartridge.LoaderUid is not { } loaderUid
                || !TryComp<CartridgeLoaderComponent>(loaderUid, out var loader)
                || loader.ActiveProgram != cartridgeUid
                || !TryGetNanoChatNumber(loaderUid, out var currentNumber)
                || currentNumber != nanoChatNumber)
                continue;

            UpdateUiState(loaderUid, currentNumber);
        }
    }

    private void UpdateUiState(
        EntityUid loader,
        uint? nanoChatNumber,
        string? message = null,
        bool isError = false)
        => _cartridgeLoader.UpdateCartridgeUiState(
            loader,
            CreateUiState(nanoChatNumber, message, isError));

    private SpesoVaultUiState CreateUiState(
        uint? nanoChatNumber,
        string? message = null,
        bool isError = false)
    {
        var balance = nanoChatNumber is { } number ? _wallet.GetBalance(number) : 0;
        var transactions = nanoChatNumber is { } accountNumber
            ? _wallet.GetTransactions(accountNumber)
            : new List<SpesoVaultLogEntry>();
        return new SpesoVaultUiState(nanoChatNumber, balance, transactions, message, isError);
    }
}
