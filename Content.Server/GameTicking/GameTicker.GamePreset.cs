using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using Content.Server._Starlight.GameTicking;
using Content.Server.GameTicking.Presets;
using Content.Server.Maps;
using Content.Shared.CCVar;
using Content.Shared.GameTicking.Components;
using Content.Shared.Maps;
using JetBrains.Annotations;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Content.Shared.Database;

using Content.Shared._Starlight.EntityTable;

namespace Content.Server.GameTicking;

public sealed partial class GameTicker
{
    public const float PresetFailedCooldownIncrease = 30f;

    /// <summary>
    /// The selected preset that will be used at the start of the next round.
    /// </summary>
    public GamePresetPrototype? Preset { get; private set; }

    /// <summary>
    /// The selected preset that will be shown at the lobby screen to fool players.
    /// </summary>
    public GamePresetPrototype? Decoy { get; private set; }

    /// <summary>
    /// The preset that's currently active.
    /// </summary>
    public GamePresetPrototype? CurrentPreset { get; private set; }

    /// <summary>
    /// Countdown to the preset being reset to the server default.
    /// </summary>
    public int? ResetCountdown;

    private bool StartPreset(ICommonSession[] origReadyPlayers, bool force)
    {
        _sawmill.Info($"Attempting to start preset '{CurrentPreset?.ID}'");
        var startAttempt = new RoundStartAttemptEvent(origReadyPlayers, force);
        RaiseLocalEvent(startAttempt);

        if (!startAttempt.Cancelled)
            return true;

        var presetTitle = CurrentPreset != null ? Loc.GetString(CurrentPreset.ModeTitle) : string.Empty;

        void FailedPresetRestart()
        {
            SendServerMessage(Loc.GetString("game-ticker-start-round-cannot-start-game-mode-restart",
                ("failedGameMode", presetTitle)));
            RestartRound();
            DelayStart(TimeSpan.FromSeconds(PresetFailedCooldownIncrease));
        }

        if (_cfg.GetCVar(CCVars.GameLobbyFallbackEnabled))
        {
            // Starlight - start
            var fallbackPresets = _cfg.GetCVar(CCVars.GameLobbyFallbackPreset)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            // Starlight - end
            var startFailed = true;

            _sawmill.Info($"Fallback - Failed to start round, attempting to start fallback presets.");
            foreach (var preset in fallbackPresets)
            {
                // Starlight - start
                if (!TryFindGamePreset(preset, out var fallbackPreset))
                {
                    _sawmill.Warning($"Fallback - Unknown preset '{preset}', skipping.");
                    continue;
                }
                // Starlight - end

                _sawmill.Info($"Fallback - Clearing up gamerules");
                ClearGameRules();
                _sawmill.Info($"Fallback - Attempting to start '{preset}'");
                SetGamePreset(fallbackPreset, resetDelay: 1); // Starlight
                AddGamePresetRules();
                StartGamePresetRules();

                startAttempt.Uncancel();
                RaiseLocalEvent(startAttempt);

                if (!startAttempt.Cancelled)
                {
                    _chatManager.SendAdminAnnouncement(
                        Loc.GetString("game-ticker-start-round-cannot-start-game-mode-fallback",
                            ("failedGameMode", presetTitle),
                            ("fallbackMode", Loc.GetString(fallbackPreset.ModeTitle)))); // Starlight
                    RefreshLateJoinAllowed();
                    startFailed = false;
                    break;
                }
                _sawmill.Info($"Fallback - '{preset}' failed to start.");
            }

            if (startFailed)
            {
                FailedPresetRestart();
                return false;
            }
        }

        else
        {
            _sawmill.Info($"Fallback - Failed to start preset but fallbacks are disabled. Returning to Lobby.");
            FailedPresetRestart();
            return false;
        }

        return true;
    }

    private void InitializeGamePreset()
    {
        SetGamePreset(LobbyEnabled ? _cfg.GetCVar(CCVars.GameLobbyDefaultPreset) : "sandbox");
        //SubscribeAllEvent<PresetConditionCheckEvent>(CheckPresetCondition); // Starlight
    }

    #region Starlight
    private void CheckPresetCondition(PresetConditionCheckEvent ev)
    {
        if (CurrentPreset != null)
            ev.Valid = ev.Presets.Contains(CurrentPreset.ID);
    }
    #endregion

    public void SetGamePreset(GamePresetPrototype? preset, bool force = false, GamePresetPrototype? decoy = null, int? resetDelay = null)
    {
        // Do nothing if this game ticker is a dummy!
        if (DummyTicker)
            return;

        if (resetDelay is not null)
        {
            ResetCountdown = resetDelay.Value;
            // Reset counter is checked and changed at the end of each round
            // So if the game is in the lobby, the first requested round will happen before the check, and we need one less check
            if (CurrentPreset is null)
                ResetCountdown = resetDelay.Value - 1;
        }
        else
        {
            ResetCountdown = null;
        }

        Preset = preset;
        Decoy = decoy;
        ValidateMap();
        UpdateInfoText();

        if (force)
        {
            StartRound(true);
        }
    }

    public void SetGamePreset(string preset, bool force = false, int? resetDelay = null)
    {
        var proto = FindGamePreset(preset);
        if (proto != null)
            SetGamePreset(proto, force, null, resetDelay);
    }

    public GamePresetPrototype? FindGamePreset(string preset)
    {
        if (_prototypeManager.TryIndex(preset, out GamePresetPrototype? presetProto))
            return presetProto;

        foreach (var proto in _prototypeManager.EnumeratePrototypes<GamePresetPrototype>())
        {
            foreach (var alias in proto.Alias)
            {
                if (preset.Equals(alias, StringComparison.InvariantCultureIgnoreCase))
                    return proto;
            }
        }

        return null;
    }

    public bool TryFindGamePreset(string preset, [NotNullWhen(true)] out GamePresetPrototype? prototype)
    {
        prototype = FindGamePreset(preset);

        return prototype != null;
    }

    public bool IsMapEligible(GameMapPrototype map)
    {
        if (Preset == null)
            return true;

        if (Preset.MapPool == null || !_prototypeManager.TryIndex<GameMapPoolPrototype>(Preset.MapPool, out var pool))
            return true;

        return pool.Maps.Contains(map.ID);
    }

    private void ValidateMap()
    {
        if (Preset == null || _gameMapManager.GetSelectedMap() is not { } map)
            return;

        if (Preset.MapPool == null ||
            !_prototypeManager.TryIndex<GameMapPoolPrototype>(Preset.MapPool, out var pool))
            return;

        if (pool.Maps.Contains(map.ID))
            return;

        _gameMapManager.SelectMapRandom();
    }

    private bool AddGamePresetRules()
    {
        RoundStartTimeSpan = _gameTiming.CurTime; // Starlight - Ensure this value is set to *something* before adding gamerules, mainly because of SLDynamic.

        if (DummyTicker || Preset == null)
            return false;

        _currentDecoy = Decoy; // Starlight-edit
        CurrentPreset = Preset;
        RaiseLocalEvent(new DynamicRuleCooldownRoundInitializingEvent(Preset)); // Starlight
        // Starlight - start
        /*foreach (var rule in Preset.Rules)
        {
            AddFilteredGameRule(rule);
        }*/
        // Starlight - end

        // Starlight begin - Notify admins of preset now that it is locked in.
        if (Preset.ID != "Secret") _chatManager.SendAdminAnnouncement($"Round preset selected: {Preset.ID}.");
        _adminLogger.Add(LogType.RoundstartRulesAdded, LogImpact.High, $"Round preset selected: {Preset.ID}.");
        // Starlight end

        // Starlight - start
        //  Moved this here so you could see what subgamemodes roll if you're an admin.
        foreach (var rule in Preset.Rules)
        {
            AddFilteredGameRule(rule);
        }
        // Starlight - end

        return true;
    }

    private void TryResetPreset()
    {
        if (ResetCountdown is null || ResetCountdown-- > 0)
            return;

        InitializeGamePreset();
        ResetCountdown = null;
    }

    public void StartGamePresetRules()
    {
        // May be touched by the preset during init.
        var rules = new List<EntityUid>(GetAddedGameRules());
        foreach (var rule in rules)
        {
            // Starlight start
            // We're only handling rules that aren't intentionally delayed. If a rule _is_ supposed to be delayed, ignore it.
            if (HasComp<DelayedStartRuleComponent>(rule))
                continue;
            // Starlight end
            StartGameRule(rule);
        }

        // Starlight start
        // We're not ingame yet, so if gamerules were added during the StartGameRule pass,
        // they weren't started automatically. This leads to a bit of a chicken-and-egg
        // problem, as the engine otherwise assumes that StartGamePresetRules will have
        // moved any existing GameRule objects to a started state. To make this invariant
        // hold properly, we continue iterating over the game rules until all are started.
        var expectedRuleCount = rules.Count;
        rules = new List<EntityUid>(GetAddedGameRules());
        // The iteration count limit is supposed to prevent us from infinite looping in
        // the event that a rule adds a copy of itself.
        var iteration = 0;
        const int maxIterations = 5;
        while (expectedRuleCount != rules.Count && iteration < maxIterations)
        {
            Log.Warning($"Rules added while starting preset rules - count updated from {expectedRuleCount} to {rules.Count}. Doing another pass to start extra rule(s)...");
            foreach (var rule in rules)
            {
                // We're only handling rules that aren't intentionally delayed. If a rule _is_ supposed to be delayed, ignore it.
                if (HasComp<DelayedStartRuleComponent>(rule))
                    continue;
                StartGameRule(rule);
            }

            expectedRuleCount = rules.Count;
            rules = new List<EntityUid>(GetAddedGameRules());

            iteration += 1;
        }

        if (iteration == maxIterations && expectedRuleCount != rules.Count)
        {
            _sawmill.Error($"Rule startup did not converge within {maxIterations} passes, continuing regardless - unstarted rules: {string.Join(", ", rules.Where(rule => !(HasComp<ActiveGameRuleComponent>(rule) || HasComp<EndedGameRuleComponent>(rule))).Select<EntityUid, string>(rule => ToPrettyString(rule)))}");
        }
        // Starlight end
    }

    /// <inhereitdoc cref="GetMinimumPlayerCount(GamePresetPrototype)"/>
    [PublicAPI]
    public int GetMinimumPlayerCount(ProtoId<GamePresetPrototype> proto)
    {
        if (!_prototypeManager.Resolve(proto, out var preset))
            return 0;

        return GetMinimumPlayerCount(preset);
    }

    /// <summary>
    /// Gets the minimum number of players required for a game preset to start.
    /// Checks both the preset itself, and all rules to find the minimum.
    /// </summary>
    /// <param name="proto">Game preset prototype we're checking.</param>
    /// <returns>Minimum number of players required for the rule to start.</returns>
    [PublicAPI]
    public int GetMinimumPlayerCount(GamePresetPrototype proto)
    {
        var min = proto.MinPlayers ?? 0;
        foreach (var entProto in proto.Rules)
        {
            if (!_prototypeManager.Resolve(entProto, out var ent))
                continue;

            if (!ent.TryGetComponent<GameRuleComponent>(out var rule, Factory))
                continue;

            min = Math.Max(min, rule.MinPlayers);
        }

        return min;
    }

    private void IncrementRoundNumber()
    {
        var playerIds = _playerGameStatuses.Keys.Select(player => player.UserId).ToArray();
        var serverName = _cfg.GetCVar(CCVars.AdminLogsServerName);

        // TODO FIXME AAAAAAAAAAAAAAAAAAAH THIS IS BROKEN
        // Task.Run as a terrible dirty workaround to avoid synchronization context deadlock from .Result here.
        // This whole setup logic should be made asynchronous so we can properly wait on the DB AAAAAAAAAAAAAH
        var task = Task.Run(async () =>
        {
            var server = await _dbEntryManager.ServerEntity;
            return await _db.AddNewRound(server, playerIds);
        });

        _taskManager.BlockWaitOnTask(task);

        // Starlight-start
        _replayRoundPlayerInfo = null;
        _replayRoundText = null;
        _replayCardsText = null;
        // Starlight-end

        RoundId = task.GetAwaiter().GetResult();
    }
}
