using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Voting;

[Serializable, NetSerializable]
public enum ExtendLobbyVoteBlockReason : byte
{
    None,
    Disabled,
    NotInLobby,
    Paused,
    TooLate,
    LimitReached,
}

[Serializable, NetSerializable]
public sealed class ExtendLobbyVoteStatusEvent(ExtendLobbyVoteBlockReason reason) : EntityEventArgs
{
    public ExtendLobbyVoteBlockReason Reason = reason;
}
