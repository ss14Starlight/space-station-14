using Content.Server._Starlight.Voting;
using Content.Server.GameTicking;
using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.Voting;
using Content.Shared.Database;
using Content.Shared.Voting;
using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Content.Server.Voting.Managers;

public sealed partial class VoteManager
{
    /// <summary>
    /// Forces every player's "can call vote" state to be resent.
    /// </summary>
    public void RefreshCanCallVote() => DirtyCanCallVoteAll();

    private bool CanCallExtendLobbyVote()
        => _entityManager.System<ExtendLobbyVoteSystem>().GetBlockReason() == ExtendLobbyVoteBlockReason.None;

    private void CreateExtendLobbyVote(ICommonSession? initiator)
    {
        var ticker = _entityManager.System<GameTicker>();
        if (ticker.RunLevel != GameRunLevel.PreRoundLobby)
            return;

        var extendSystem = _entityManager.System<ExtendLobbyVoteSystem>();
        var lobbyId = extendSystem.LobbyId;

        var extendTime = _cfg.GetCVar(StarlightCCVars.VoteExtendLobbyTime);
        var alone = _playerManager.PlayerCount == 1 && initiator != null;
        var options = new VoteOptions
        {
            Title = Loc.GetString("ui-vote-extend-lobby-title", ("seconds", extendTime)),
            Options =
            {
                (Loc.GetString("ui-vote-extend-lobby-yes"), "yes"),
                (Loc.GetString("ui-vote-extend-lobby-no"), "no"),
                (Loc.GetString("ui-vote-extend-lobby-abstain"), "abstain"),
            },
            Duration = TimeSpan.FromSeconds(_cfg.GetCVar(StarlightCCVars.VoteTimerExtendLobby)),
        };

        if (alone)
            options.InitiatorTimeout = TimeSpan.FromSeconds(10);

        WirePresetVoteInitiator(options, initiator);

        var vote = CreateVote(options);

        extendSystem.AddCall();
        TimeoutStandardVote(StandardVoteType.ExtendLobby, TimeSpan.FromSeconds(_cfg.GetCVar(StarlightCCVars.VoteExtendLobbyCooldown)));

        vote.OnFinished += (_, _) =>
        {
            var votesYes = vote.VotesPerOption["yes"];
            var votesNo = vote.VotesPerOption["no"];
            var total = votesYes + votesNo;

            var ratioRequired = _cfg.GetCVar(StarlightCCVars.VoteExtendLobbyRequiredRatio);
            if (total == 0 || votesYes / (float) total < ratioRequired)
            {
                _adminLogger.Add(LogType.Vote, LogImpact.Low, $"Extend lobby vote failed: {votesYes}/{votesNo}");
                _chatManager.DispatchServerAnnouncement(
                    Loc.GetString("ui-vote-extend-lobby-failed", ("ratio", ratioRequired)));
                return;
            }

            // The lobby the vote was called in may have ended, for example by an admin restarting the round.
            if (extendSystem.LobbyId != lobbyId || !ticker.DelayStart(TimeSpan.FromSeconds(extendTime)))
            {
                _adminLogger.Add(LogType.Vote, LogImpact.Low, $"Extend lobby vote succeeded, but its lobby is already over: {votesYes}/{votesNo}");
                _chatManager.DispatchServerAnnouncement(Loc.GetString("ui-vote-extend-lobby-too-late"));
                return;
            }

            _adminLogger.Add(LogType.Vote, LogImpact.Low, $"Extend lobby vote succeeded: {votesYes}/{votesNo}");
            _chatManager.DispatchServerAnnouncement(Loc.GetString("ui-vote-extend-lobby-succeeded"));
        };

        if (initiator != null)
            vote.CastVote(initiator, 0);
    }
}
