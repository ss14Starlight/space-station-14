using Content.Server.GameTicking;
using Content.Server.Voting.Managers;
using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.Voting;
using Content.Shared.CCVar;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.Voting;

public sealed partial class ExtendLobbyVoteSystem : EntitySystem
{
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private IVoteManager _voteManager = default!;

    private static readonly TimeSpan _checkInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// How many extension votes were called in the current lobby, including failed ones.
    /// </summary>
    [ViewVariables]
    public int Calls;

    /// <summary>
    /// Increases every time a new lobby starts, so a vote can tell whether its lobby is still active.
    /// </summary>
    [ViewVariables]
    public int LobbyId { get; private set; }

    [ViewVariables]
    public ExtendLobbyVoteBlockReason BlockReason { get; private set; } = ExtendLobbyVoteBlockReason.NotInLobby;

    private TimeSpan _nextCheck;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GameRunLevelChangedEvent>(OnRunLevelChanged);
        _playerManager.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _playerManager.PlayerStatusChanged -= OnPlayerStatusChanged;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextCheck)
            return;

        _nextCheck = _timing.CurTime + _checkInterval;
        UpdateBlockReason();
    }

    public void AddCall()
    {
        Calls++;
        UpdateBlockReason();
    }

    public ExtendLobbyVoteBlockReason GetBlockReason()
    {
        if (!_cfg.GetCVar(CCVars.VoteEnabled) || !_cfg.GetCVar(StarlightCCVars.VoteExtendLobbyEnabled))
            return ExtendLobbyVoteBlockReason.Disabled;

        if (_ticker.RunLevel != GameRunLevel.PreRoundLobby || _ticker.LobbyCountdownEnd == TimeSpan.Zero)
            return ExtendLobbyVoteBlockReason.NotInLobby;

        if (Calls >= _cfg.GetCVar(StarlightCCVars.VoteExtendLobbyMaxCalls))
            return ExtendLobbyVoteBlockReason.LimitReached;

        if (_ticker.Paused)
            return ExtendLobbyVoteBlockReason.Paused;

        var remaining = _ticker.LobbyCountdownEnd - _ticker.RoundPreloadTime - _timing.CurTime;
        if (remaining <= TimeSpan.FromSeconds(_cfg.GetCVar(StarlightCCVars.VoteTimerExtendLobby)))
            return ExtendLobbyVoteBlockReason.TooLate;

        return ExtendLobbyVoteBlockReason.None;
    }

    private void UpdateBlockReason()
    {
        var reason = GetBlockReason();
        if (reason == BlockReason)
            return;

        BlockReason = reason;
        RaiseNetworkEvent(new ExtendLobbyVoteStatusEvent(reason));

        if (_voteManager is VoteManager voteManager)
            voteManager.RefreshCanCallVote();
    }

    private void OnRunLevelChanged(GameRunLevelChangedEvent ev)
    {
        if (ev.New == GameRunLevel.PreRoundLobby)
        {
            Calls = 0;
            LobbyId++;
        }

        UpdateBlockReason();
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus == SessionStatus.InGame)
            RaiseNetworkEvent(new ExtendLobbyVoteStatusEvent(BlockReason), args.Session);
    }
}
