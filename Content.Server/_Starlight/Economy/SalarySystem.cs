using System.Linq;
using Content.Server._NullLink.PlayerData;
using Content.Server.Chat.Managers;
using Content.Server.GameTicking.Events;
using Content.Server.Mind;
using Content.Server.Roles;
using Content.Shared._NullLink;
using Content.Shared.Chat;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mind;
using Content.Shared._Starlight.CCVar;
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
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _time = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private RoleSystem _roles = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private IConfigurationManager _configurationManager = default!;

    private float _delayAccumulator = 0f;
    private readonly Stopwatch _stopwatch = new();
    private readonly Dictionary<ICommonSession, TimeSpan> _lastSalary = [];
    private static readonly ProtoId<SalariesPrototype> _standArtId = "standart";
    private SalariesPrototype _salaries = null!;
    private float _defaultBonusMultiplier = 1.0f;

    public override void Initialize()
    {
        SubscribeLocalEvent<RoundStartingEvent>(ev => _lastSalary.Clear());
        _configurationManager.OnValueChanged(StarlightCCVars.SalaryMultiplier, UpdateBonusMultiplier, true);

        _salaries = _prototypes.Index(_standArtId);

        base.Initialize();
    }

    private void UpdateBonusMultiplier(float value)
        => _defaultBonusMultiplier = value;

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

    private int CalculateSalaryWithBonuses(int baseSalary, ICommonSession session, string source)
    {
        var bonusMultiplier = _defaultBonusMultiplier;

        if (_nullLinkRoles.TryGetPlayerData(session.UserId, out var playerData))
        {

            foreach (var bonus in _prototypes.EnumeratePrototypes<SalaryRoleBonusPrototype>())
                if (bonus.Roles.Any(playerData.Roles.Contains))
                    bonusMultiplier += bonus.Multiplayer;
        }

        var sourceModifier = GetStationSalaryModifier("Everyone") + GetStationSalaryModifier(source);
        var multiplier = Math.Max(0.2f, 1f + sourceModifier); // Minimum income is 20% of the base salary
        bonusMultiplier = Math.Max(0f, bonusMultiplier); // Bonus has to be positive
        var credits = (int)Math.Ceiling(baseSalary * bonusMultiplier * multiplier);
        return HasComp<MarkedForDeathComponent>(session.AttachedEntity)
            ? AntagTraitCreditBonus.Apply(credits) : credits;
    }

    private float GetStationSalaryModifier(string source)
    {
        var modifier = 0f;
        var query = _entityManager.EntityQueryEnumerator<SecureCommandTerminalStationComponent>();
        while (query.MoveNext(out _, out var comp))
            modifier += comp.SalaryModifiers.GetValueOrDefault(source);

        return modifier;
    }

    private string GetSalarySourceName(string source)
        => Loc.TryGetString($"secure-terminal-salary-source-{source.ToLowerInvariant().Replace(' ', '-')}", out var name)
            ? name
            : source;

    internal int PaySalary(ICommonSession session)
    {
        if (!_mind.TryGetMind(session.UserId, out var mind))
            return 0;

        return PaySalary(session, (mind.Value.Owner, mind.Value.Comp));
    }

    private int PaySalary(ICommonSession session, Entity<MindComponent?> mind)
    {
        if (!_playerResources.TryGetResource(session, "credits", out _))
            return 0;

        var total = 0;
        var roles = _roles.MindGetAllRoleInfo(mind);
        foreach (var role in roles)
        {
            if (!_salaries.Jobs.TryGetValue(role.Prototype, out var salary))
                continue;

            var sender = _salaries.Sender.GetValueOrDefault(role.Prototype, "NanoTrasen");
            var amount = CalculateSalaryWithBonuses(salary, session, sender);
            _playerResources.TryUpdateResource(session, "credits", amount);

            var senderName = GetSalarySourceName(sender);
            var message = Loc.GetString("economy-chat-salary-message", ("amount", amount), ("sender", senderName));
            var wrappedMessage = Loc.GetString("economy-chat-salary-wrapped-message", ("amount", amount), ("sender", senderName), ("senderColor", "#2384CE"));
            _chat.ChatMessageToOne(ChatChannel.Notifications, message, wrappedMessage, default, false, session.Channel, Color.FromHex("#57A3F7"));
            total += amount;
        }

        return total;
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
