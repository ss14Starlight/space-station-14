using System.Linq;
using Content.Server._NullLink.PlayerData;
using Content.Server.Chat.Managers;
using Content.Server.CartridgeLoader;
using Content.Server.GameTicking.Events;
using Content.Server.Mind;
using Content.Server.Roles;
using Content.Server._Starlight.CartridgeLoader.Cartridges;
using Content.Shared._NullLink;
using Content.Shared.Chat;
using Content.Shared.GameTicking;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mind;
using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.CartridgeLoader.Cartridges;
using Content.Shared.Inventory;
using Content.Shared.PDA;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Content.Server._Starlight.SecureTerminal;
using Content.Shared._Starlight.Economy;
using Content.Shared._Starlight.Traits.Antags;

namespace Content.Server._Starlight.Economy;

public sealed partial class SalarySystem : SharedSalarySystem
{
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private INullLinkPlayerManager _nullLinkRoles = default!;
    [Dependency] private IPlayerRolesManager _playerRolesManager = default!;
    [Dependency] private ISharedNullLinkPlayerResourcesManager _playerResources = default!;
    [Dependency] private SpesoWalletSystem _spesoWallet = default!;
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _time = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private RoleSystem _roles = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IConfigurationManager _configurationManager = default!;

    private float _delayAccumulator = 0f;
    private readonly Stopwatch _stopwatch = new();
    private readonly Dictionary<ICommonSession, TimeSpan> _lastSalary = [];
    private static readonly ProtoId<SalariesPrototype> _standArtId = "standart";
    private const int RoundStartSpesoSalaryMultiplier = 2;
    private SalariesPrototype _salaries = null!;
    private float _creditSalaryMultiplier = 1f;
    private int _salaryCreditAmount = 50;

    public override void Initialize()
    {
        _configurationManager.OnValueChanged(StarlightCCVars.SalaryMultiplier, UpdateCreditSalaryMultiplier, true);
        _configurationManager.OnValueChanged(StarlightCCVars.SalaryCreditAmount, UpdateSalaryCreditAmount, true);

        _salaries = _prototypes.Index(_standArtId);

        base.Initialize();
    }

    [SubscribeLocalEvent]
    private void OnRoundStarting(RoundStartingEvent _) => _lastSalary.Clear();

    [SubscribeLocalEvent]
    internal void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        if (args.LateJoin || args.JobId is not { } jobId)
            return;

        PayRoundStartSpesoSalary(args.Player, jobId);
    }

    private void UpdateCreditSalaryMultiplier(float value) => _creditSalaryMultiplier = value;

    private void UpdateSalaryCreditAmount(int value) => _salaryCreditAmount = Math.Max(0, value);

    public override void Update(float frameTime)
    {
        _delayAccumulator += frameTime;
        if (_delayAccumulator > 2)
        {
            _delayAccumulator = 0;
            _stopwatch.Restart();

            var query = _playerRolesManager.Players.GetEnumerator();
            while (query.MoveNext() && query.Current != null && _stopwatch.Elapsed < TimeSpan.FromMilliseconds(0.1))
            {
                if (!_lastSalary.TryGetValue(query.Current.Session, out var lastTime))
                {
                    _lastSalary.Add(query.Current.Session, _time.CurTime);
                    continue;
                }
                if (!_entityManager.TryGetComponent<MobStateComponent>(query.Current.Session.AttachedEntity, out var state)
                    || state.CurrentState == MobState.Critical
                    || state.CurrentState == MobState.Dead)
                    continue;
                if (_time.CurTime - lastTime > TimeSpan.FromMinutes(15)
                    && _mind.TryGetMind(query.Current.Session.UserId, out var mind))
                {
                    PaySalary(query.Current.Session, (mind.Value.Owner, mind.Value.Comp));

                    _lastSalary[query.Current.Session] = _time.CurTime;
                }
            }
        }
    }

    private int CalculateCreditSalaryWithBonuses(int baseSalary, ICommonSession session, string source)
    {
        var bonusMultiplier = _creditSalaryMultiplier;

        if (_nullLinkRoles.TryGetPlayerData(session.UserId, out var playerData))
        {

            foreach (var bonus in _prototypes.EnumeratePrototypes<SalaryRoleBonusPrototype>())
                if (bonus.Roles.Any(playerData.Roles.Contains))
                    bonusMultiplier += bonus.Multiplayer;
        }

        var sourceModifier = GetStationSalaryModifier("Everyone") + GetStationSalaryModifier(source);
        var multiplier = Math.Max(0.2f, 1f + sourceModifier); // Minimum income is 20% of the base salary
        bonusMultiplier = Math.Max(0f, bonusMultiplier); // Bonus has to be positive
        var salaryAmount = (int)Math.Ceiling(baseSalary * bonusMultiplier * multiplier);
        return HasComp<MarkedForDeathComponent>(session.AttachedEntity)
            ? AntagTraitCreditBonus.Apply(salaryAmount)
            : salaryAmount;
    }

    private float GetStationSalaryModifier(string source)
    {
        var modifier = 0f;
        var query = _entityManager.EntityQueryEnumerator<SecureCommandTerminalStationComponent>();
        while (query.MoveNext(out _, out var comp))
            modifier += comp.SalaryModifiers.GetValueOrDefault(source);

        return modifier;
    }

    internal int PaySalary(ICommonSession session)
    {
        if (!_mind.TryGetMind(session.UserId, out var mind))
            return 0;

        return PaySalary(session, (mind.Value.Owner, mind.Value.Comp));
    }

    private int PaySalary(ICommonSession session, Entity<MindComponent?> mind)
    {
        var roles = _roles.MindGetAllRoleInfo(mind).ToArray();
        var creditAmount = 0;
        if (_playerResources.TryGetResource(session, "credits", out _))
        {
            var creditSalarySource = roles
                .Where(role => _salaries.Jobs.ContainsKey(role.Prototype))
                .Select(role => _salaries.Sender.GetValueOrDefault(role.Prototype, "NanoTrasen"))
                .FirstOrDefault() ?? "NanoTrasen";
            creditAmount = CalculateCreditSalaryWithBonuses(_salaryCreditAmount, session, creditSalarySource);
            if (creditAmount > 0)
                _playerResources.TryUpdateResource(session, "credits", creditAmount);
        }

        foreach (var role in roles)
        {
            if (!_salaries.Jobs.TryGetValue(role.Prototype, out var salary))
                continue;

            var sender = _salaries.Sender.GetValueOrDefault(role.Prototype, "NanoTrasen");
            if (TryPaySpesoSalary(session, salary, sender, out var paidSpesos))
                SendSalaryMessage(session, paidSpesos, sender);
        }

        return creditAmount;
    }

    private bool PayRoundStartSpesoSalary(ICommonSession session, string jobId)
    {
        if (!_salaries.Jobs.TryGetValue(jobId, out var salary) || salary <= 0)
            return false;

        var sender = _salaries.Sender.GetValueOrDefault(jobId, "NanoTrasen");
        var roundStartAmount = (long)salary * RoundStartSpesoSalaryMultiplier;
        if (!TryPaySpesoSalary(session, roundStartAmount, sender, out var spesoAmount))
            return false;

        SendSalaryMessage(session, spesoAmount, sender);
        return true;
    }

    private bool TryPaySpesoSalary(
        ICommonSession session,
        long salaryAmount,
        string sender,
        out long spesoAmount)
    {
        spesoAmount = salaryAmount;
        if (salaryAmount <= 0)
        {
            spesoAmount = 0;
            return false;
        }

        if (!TryGetSpesoSalaryWallet(session, out var nanoChatNumber, out var notifyWithheld))
        {
            if (notifyWithheld)
                SendSalaryWithheldMessage(session, salaryAmount, sender);

            spesoAmount = 0;
            return false;
        }

        if (_spesoWallet.TryCredit(
                nanoChatNumber,
                spesoAmount,
                sender,
                string.Empty,
                out _,
                SpesoVaultLogEntryType.Salary))
            return true;

        Log.Warning($"Could not credit {spesoAmount} Spesos from {sender} to NanoChat wallet {nanoChatNumber}.");
        SendSalarySpesoRejectedMessage(session, salaryAmount, sender);
        spesoAmount = 0;
        return false;
    }

    private bool TryGetSpesoSalaryWallet(
        ICommonSession session,
        out uint nanoChatNumber,
        out bool notifyWithheld)
    {
        nanoChatNumber = default;
        notifyWithheld = true;
        if (session.AttachedEntity is not { } holder)
        {
            notifyWithheld = false;
            return false;
        }

        EntityUid pda;
        if (HasComp<StationAiHeldComponent>(holder))
        {
            if (!_spesoWallet.TryGetWalletForHolder(holder, out nanoChatNumber, out pda))
                return false;
        }
        else
        {
            if (!_inventory.HasSlot(holder, "id"))
            {
                notifyWithheld = false;
                return false;
            }

            if (!_inventory.TryGetSlotEntity(holder, "id", out var idSlotPda)
                || idSlotPda is not { } idPda
                || !TryComp<PdaComponent>(idPda, out var idPdaComponent)
                || !_spesoWallet.TryGetWalletForPda((idPda, idPdaComponent), holder, out nanoChatNumber))
            {
                nanoChatNumber = default;
                return false;
            }

            pda = idPda;
        }

        if (!_cartridgeLoader.TryGetProgram<SpesoVaultCartridgeComponent>(
                pda,
                out _,
                installedOnly: true))
        {
            nanoChatNumber = default;
            return false;
        }

        return true;
    }

    private void SendSalaryMessage(ICommonSession session, long spesos, string sender)
    {
        var message = Loc.GetString(
            "economy-chat-salary-speso-message",
            ("spesos", spesos),
            ("sender", sender));
        var wrappedMessage = Loc.GetString(
            "economy-chat-salary-speso-wrapped-message",
            ("spesos", spesos),
            ("sender", sender),
            ("senderColor", "#2384CE"));
        _chat.ChatMessageToOne(ChatChannel.Notifications, message, wrappedMessage, default, false, session.Channel, Color.FromHex("#57A3F7"));
    }

    private void SendSalaryWithheldMessage(ICommonSession session, long amount, string sender)
    {
        var message = Loc.GetString(
            "economy-chat-salary-speso-withheld-message",
            ("amount", amount),
            ("sender", sender));
        var wrappedMessage = Loc.GetString(
            "economy-chat-salary-speso-withheld-wrapped-message",
            ("amount", amount),
            ("sender", sender),
            ("senderColor", "#2384CE"));
        _chat.ChatMessageToOne(ChatChannel.Notifications, message, wrappedMessage, default, false, session.Channel, Color.FromHex("#D9534F"));
    }

    private void SendSalarySpesoRejectedMessage(ICommonSession session, long amount, string sender)
    {
        var message = Loc.GetString(
            "economy-chat-salary-speso-rejected-message",
            ("amount", amount),
            ("sender", sender));
        var wrappedMessage = Loc.GetString(
            "economy-chat-salary-speso-rejected-wrapped-message",
            ("amount", amount),
            ("sender", sender),
            ("senderColor", "#2384CE"));
        _chat.ChatMessageToOne(ChatChannel.Notifications, message, wrappedMessage, default, false, session.Channel, Color.FromHex("#D9534F"));
    }

    internal void Donate(ICommonSession session, int amount)
    {
        if (!_playerResources.TryGetResource(session, "credits", out var balance))
            return;

        if (HasComp<MarkedForDeathComponent>(session.AttachedEntity))
            amount = AntagTraitCreditBonus.Apply(amount);
        _playerResources.TryUpdateResource(session, "credits", amount);

        // We need to make a prototype
        var i = _random.Next(0, 20);
        var message = Loc.GetString($"economy-chat-donate-{i}-message", ("amount", amount));
        var wrappedMessage = Loc.GetString($"economy-chat-donate-{i}-wrapped-message", ("amount", amount));
        _chat.ChatMessageToOne(ChatChannel.Notifications, message, wrappedMessage, default, false, session.Channel, Color.FromHex("#57A3F7"));
    }
}
