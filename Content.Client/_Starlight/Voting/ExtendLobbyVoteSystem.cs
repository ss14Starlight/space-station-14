using Content.Shared._Starlight.Voting;

namespace Content.Client._Starlight.Voting;

public sealed class ExtendLobbyVoteSystem : EntitySystem
{
    public ExtendLobbyVoteBlockReason BlockReason { get; private set; } = ExtendLobbyVoteBlockReason.NotInLobby;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<ExtendLobbyVoteStatusEvent>(OnStatus);
    }

    private void OnStatus(ExtendLobbyVoteStatusEvent ev)
        => BlockReason = ev.Reason;

    /// <summary>
    /// Returns the localized explanation for the current block reason, or null if there is no specific one.
    /// </summary>
    public string? GetBlockReasonText()
        => BlockReason switch
        {
            ExtendLobbyVoteBlockReason.NotInLobby => Loc.GetString("ui-vote-extend-lobby-unavailable-not-lobby"),
            ExtendLobbyVoteBlockReason.Paused => Loc.GetString("ui-vote-extend-lobby-unavailable-paused"),
            ExtendLobbyVoteBlockReason.TooLate => Loc.GetString("ui-vote-extend-lobby-unavailable-too-late"),
            ExtendLobbyVoteBlockReason.LimitReached => Loc.GetString("ui-vote-extend-lobby-unavailable-limit"),
            _ => null,
        };
}
