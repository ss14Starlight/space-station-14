using Content.Server.Hands.Systems;
using Content.Server.Stack;
using Content.Server.CartridgeLoader;
using Content.Server._Starlight.CartridgeLoader.Cartridges;
using Content.Shared.Interaction;
using Content.Shared.Stacks;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Server.Player;
using Robust.Shared.Player;
using Content.Server.Mind;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared._NullLink;
using Content.Shared._Starlight.Computers.RemoteControl;
using Content.Shared._Starlight.Economy;
using Content.Shared._Starlight.Economy.Atm;
using Content.Shared.IdentityManagement;

namespace Content.Server._Starlight.Economy.Atm;
public sealed partial class ATMSystem : SharedATMSystem
{
    [Dependency] private IPlayerRolesManager _playerRolesManager = default!;
    [Dependency] private ISharedNullLinkPlayerResourcesManager _playerResources = default!;
    [Dependency] private SpesoWalletSystem _spesoWallet = default!;
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;
    [Dependency] private SharedRemoteControlConsoleSystem _remoteControl = default!;
    [Dependency] private UserInterfaceSystem _uiSystem = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private SharedAudioSystem _audioSystem = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;

    private static readonly EntProtoId<StackComponent> _cash = "NTCredit";
    private readonly object _transferLock = new();
    public override void Initialize()
    {
        SubscribeLocalEvent<ATMComponent, BeforeActivatableUIOpenEvent>(OnBeforeActivatableUIOpen);
        SubscribeLocalEvent<NTCashComponent, AfterInteractEvent>(OnAfterInteract);
        Subs.BuiEvents<ATMComponent>(ATMUIKey.Key, subs =>
        {
            subs.Event<ATMWithdrawBuiMsg>(OnWithdraw);
            subs.Event<ATMWithdrawToPdaBuiMsg>(OnWithdrawToPda);
            subs.Event<ATMTransferBuiMsg>(OnTransfer);
        });
        base.Initialize();
    }

    private void OnWithdraw(EntityUid uid, ATMComponent component, ATMWithdrawBuiMsg args)
    {
        var accountActor = ResolveAccountActor(args.Actor);
        if (!_playerResources.TryGetResource(accountActor, "credits", out var balance) || balance < args.Amount || args.Amount <= 0)
            return;

        var newBalance = balance - args.Amount;

        _playerResources.TryUpdateResource(accountActor, "credits", -args.Amount);
        var cash = SpawnAtPosition(_cash, Transform(uid).Coordinates);
        var stack = EnsureComp<StackComponent>(cash);
        _stack.SetCount((cash, stack), args.Amount);
        _hands.TryPickup(args.Actor, cash);
        _uiSystem.SetUiState(uid, ATMUIKey.Key, new ATMBuiState() { Balance = (int)newBalance });
        _audioSystem.PlayPvs(component.WithdrawSound, uid);
    }

    private void OnWithdrawToPda(EntityUid uid, ATMComponent component, ATMWithdrawToPdaBuiMsg args)
    {
        var accountActor = ResolveAccountActor(args.Actor);
        if (!_playerResources.TryGetResource(accountActor, "credits", out var accountBalance))
        {
            SetWithdrawToPdaResult(
                uid,
                0,
                Loc.GetString("economy-atm-withdraw-pda-error-generic"),
                true);
            return;
        }

        var balance = accountBalance ?? 0;
        if (args.Amount <= 0)
        {
            SetWithdrawToPdaResult(
                uid,
                balance,
                Loc.GetString("economy-atm-withdraw-pda-error-invalid-amount"),
                true);
            return;
        }

        if (balance < args.Amount)
        {
            SetWithdrawToPdaResult(
                uid,
                balance,
                Loc.GetString("economy-atm-withdraw-pda-error-insufficient-funds"),
                true);
            return;
        }

        if (!_spesoWallet.TryGetWalletForHolder(accountActor, out var nanoChatNumber, out var pda)
            || !_cartridgeLoader.TryGetProgram<SpesoVaultCartridgeComponent>(
                pda,
                out _,
                installedOnly: true))
        {
            SetWithdrawToPdaResult(
                uid,
                balance,
                Loc.GetString("economy-atm-withdraw-pda-error-unavailable"),
                true);
            return;
        }

        if (!SpesoVaultTransactionMath.TryCalculateCreditConversion(
                _spesoWallet.GetBalance(nanoChatNumber),
                args.Amount,
                out _))
        {
            SetWithdrawToPdaResult(
                uid,
                balance,
                Loc.GetString("economy-atm-withdraw-pda-error-balance-limit"),
                true);
            return;
        }

        var actorName = Identity.Name(accountActor, EntityManager);
        if (!_spesoWallet.TryConvertCredits(
                nanoChatNumber,
                args.Amount,
                actorName,
                Loc.GetString("spesovault-credit-source-atm"),
                () => _playerResources.TryUpdateResource(accountActor, "credits", -args.Amount),
                out var walletBalanceAfter))
        {
            SetWithdrawToPdaResult(
                uid,
                balance,
                Loc.GetString("economy-atm-withdraw-pda-error-generic"),
                true);
            return;
        }

        var balanceAfter = (int) (balance - args.Amount);
        var message = Loc.GetString(
            "economy-atm-withdraw-to-pda-success",
            ("amount", args.Amount),
            ("walletBalance", walletBalanceAfter));
        SetWithdrawToPdaResult(uid, balanceAfter, message, false);
        _audioSystem.PlayPvs(component.WithdrawSound, uid);
        _adminLogger.Add(
            LogType.Action,
            LogImpact.Medium,
            $"{ToPrettyString(accountActor):player} converted {args.Amount} credits 1:1 to Spesos on NanoChat #{nanoChatNumber:D4} via {ToPrettyString(uid):entity}");
    }

    private void SetWithdrawToPdaResult(EntityUid uid, double balance, string message, bool isError) =>
        _uiSystem.SetUiState(uid, ATMUIKey.Key, new ATMBuiState
        {
            Balance = (int) balance,
            WithdrawMessage = message,
            WithdrawMessageIsError = isError,
        });

    private void OnAfterInteract(Entity<NTCashComponent> ent, ref AfterInteractEvent args)
    {
        var accountActor = ResolveAccountActor(args.User);
        if (TryComp<StackComponent>(ent.Owner, out var stack)
            && args.Target.HasValue
            && TryComp<ATMComponent>(args.Target, out var atm)
            && _playerResources.TryGetResource(accountActor, "credits", out var balance))
        {
            args.Handled = true; // If we don't do this - debug assert and crash at the dev build.
            var diff = (int)Math.Floor(stack.Count * 0.9);
            var newBalance = balance += diff;
            _playerResources.TryUpdateResource(accountActor, "credits", diff);
            QueueDel(ent);
            _uiSystem.SetUiState(args.Target.Value, ATMUIKey.Key, new ATMBuiState() { Balance = (int)newBalance! });
            _audioSystem.PlayPvs(atm.DepositSound, args.Target.Value);
        }
    }

    private void OnTransfer(EntityUid uid, ATMComponent component, ATMTransferBuiMsg args)
    {
        var accountActor = ResolveAccountActor(args.Actor);
        if (!_playerResources.TryGetResource(accountActor, "credits", out var balance) || balance < args.Amount || args.Amount < 0)
            return;

        if (string.IsNullOrWhiteSpace(args.Recipient))
        {
            _uiSystem.SetUiState(uid, ATMUIKey.Key, new ATMBuiState
            {
                Balance = (int)balance,
                Message = Loc.GetString("economy-atm-transfer-error-no-recipient"),
                IsError = true
            });
            return;
        }

        if (!_players.TryGetSessionByEntity(accountActor, out var senderSession))
        {
            _uiSystem.SetUiState(uid, ATMUIKey.Key, new ATMBuiState
            {
                Balance = (int)balance,
                Message = Loc.GetString("economy-atm-transfer-error-generic"),
                IsError = true
            });
            return;
        }

        var matches = new List<ICommonSession>();

        foreach (var reg in _playerRolesManager.Players)
        {
            if (_mind.TryGetMind(reg.Session.UserId, out _, out var mind)
                && !string.IsNullOrWhiteSpace(mind.CharacterName)
                && string.Equals(mind.CharacterName, args.Recipient, StringComparison.OrdinalIgnoreCase))
            {
                matches.Add(reg.Session);
            }
        }

        if (matches.Count != 1)
        {
            var key = matches.Count == 0
                ? "economy-atm-transfer-error-no-recipient"
                : "economy-atm-transfer-error-ambiguous";

            _uiSystem.SetUiState(uid, ATMUIKey.Key, new ATMBuiState
            {
                Balance = (int)balance,
                Message = Loc.GetString(key),
                IsError = true
            });
            return;
        }

        var recipientSession = matches[0];

        if (recipientSession.UserId == senderSession.UserId)
        {
            _uiSystem.SetUiState(uid, ATMUIKey.Key, new ATMBuiState
            {
                Balance = (int)balance,
                Message = Loc.GetString("economy-atm-transfer-error-self"),
                IsError = true
            });
            return;
        }

        lock (_transferLock)
        {
            if (!_playerResources.TryGetResource(recipientSession, "credits", out _))
            {
                _uiSystem.SetUiState(uid, ATMUIKey.Key, new ATMBuiState
                {
                    Balance = (int)balance,
                    Message = Loc.GetString("economy-atm-transfer-error-no-recipient"),
                    IsError = true
                });
                return;
            }

            var newBalance = balance -= args.Amount;

            _playerResources.TryUpdateResource(recipientSession, "credits", args.Amount);
            _playerResources.TryUpdateResource(accountActor, "credits", -args.Amount);

            var recipientName = _mind.TryGetMind(recipientSession.UserId, out _, out var rMind)
                ? rMind.CharacterName ?? recipientSession.Name
                : recipientSession.Name;

            _uiSystem.SetUiState(uid, ATMUIKey.Key, new ATMBuiState
            {
                Balance = (int)newBalance,
                Message = Loc.GetString("economy-atm-transfer-success", ("amount", args.Amount), ("recipient", recipientName)),
                IsError = false
            });

            _adminLogger.Add(
                LogType.Action,
                LogImpact.Medium,
                $"{ToPrettyString(accountActor):player} transferred {args.Amount} cr. to {recipientName} via {ToPrettyString(uid):entity}");
        }
    }

    private void OnBeforeActivatableUIOpen(Entity<ATMComponent> ent, ref BeforeActivatableUIOpenEvent args)
        => UpdateBalanceUi(ent.Owner, ResolveAccountActor(args.User));

    [SubscribeLocalEvent]
    private void OnAtmUiOpened(Entity<ATMComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey.Equals(ATMUIKey.Key))
            UpdateBalanceUi(ent.Owner, ResolveAccountActor(args.Actor));
    }

    private void UpdateBalanceUi(EntityUid atm, EntityUid accountActor)
    {
        _playerResources.TryGetResource(accountActor, "credits", out var balance);
        _uiSystem.SetUiState(atm, ATMUIKey.Key, new ATMBuiState { Balance = (int?) balance ?? 0 });
    }

    private EntityUid ResolveAccountActor(EntityUid actor)
        => _remoteControl.TryGetControllerForRemoteEntity(actor, out var controller) ? controller : actor;
}
