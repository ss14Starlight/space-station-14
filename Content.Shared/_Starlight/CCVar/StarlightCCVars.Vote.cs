using Robust.Shared.Configuration;

namespace Content.Shared._Starlight.CCVar;
public sealed partial class StarlightCCVars
{
    /// <summary>
    /// RoundEnd Vote
    /// </summary>
    public static readonly CVarDef<int> MinPlayerToVote =
        CVarDef.Create("vote.min_player_to_vote", 2);

    public static readonly CVarDef<bool> ShowRestartVotes =
        CVarDef.Create("vote.show_restart_votes", false);

    public static readonly CVarDef<bool> ShowPresetVotes =
        CVarDef.Create("vote.show_preset_votes", false);

    public static readonly CVarDef<bool> ShowMapVotes =
        CVarDef.Create("vote.show_map_votes", false);

    public static readonly CVarDef<bool> RunMapVoteAfterRestart =
        CVarDef.Create("vote.run_map_vote_after_restart", false);

    public static readonly CVarDef<bool> RunPresetVoteAfterRestart =
        CVarDef.Create("vote.run_preset_vote_after_restart", false);

    public static readonly CVarDef<int> VotingsDelay =
        CVarDef.Create("vote.votings_delay", 90);

    public static readonly CVarDef<int> MapVotingCount =
        CVarDef.Create("vote.map_voting_count", 3);

    public static readonly CVarDef<int> RoundVotingCount =
        CVarDef.Create("vote.round_voting_count", 3);

    public static readonly CVarDef<string> MapVotingChancesPrototype =
        CVarDef.Create("vote.map_voting_chances_prototype", "");

    public static readonly CVarDef<string> RoundVotingChancesPrototype =
        CVarDef.Create("vote.round_voting_chances_prototype", "Basic");

    public static readonly CVarDef<bool> ResetPresetAfterRestart =
        CVarDef.Create("game.reset_preset_after_restart", false);

    /// <summary>
    /// Whether players can call a vote to extend the pre-round lobby timer.
    /// </summary>
    public static readonly CVarDef<bool> VoteExtendLobbyEnabled =
        CVarDef.Create("vote.extend_lobby_enabled", true, CVar.SERVERONLY);

    /// <summary>
    /// How many seconds a successful lobby extension vote adds to the lobby timer.
    /// </summary>
    public static readonly CVarDef<int> VoteExtendLobbyTime =
        CVarDef.Create("vote.extend_lobby_time", 120, CVar.SERVERONLY);

    /// <summary>
    /// How many lobby extension votes can be called in a single lobby, whether they pass or not.
    /// </summary>
    public static readonly CVarDef<int> VoteExtendLobbyMaxCalls =
        CVarDef.Create("vote.extend_lobby_max_calls", 2, CVar.SERVERONLY);

    /// <summary>
    /// Cooldown in seconds before another lobby extension vote can be called.
    /// </summary>
    public static readonly CVarDef<int> VoteExtendLobbyCooldown =
        CVarDef.Create("vote.extend_lobby_cooldown", 60, CVar.SERVERONLY);

    /// <summary>
    /// Ratio of "yes" votes required for the lobby extension vote to pass.
    /// </summary>
    public static readonly CVarDef<float> VoteExtendLobbyRequiredRatio =
        CVarDef.Create("vote.extend_lobby_required_ratio", 0.5f, CVar.SERVERONLY);

    /// <summary>
    /// Duration of the lobby extension vote, in seconds.
    /// </summary>
    public static readonly CVarDef<int> VoteTimerExtendLobby =
        CVarDef.Create("vote.timer_extend_lobby", 30, CVar.SERVERONLY);
}
