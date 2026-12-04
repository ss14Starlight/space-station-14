using Content.Server._Starlight.Sound;
using Robust.Shared.Player;
using Robust.Shared.Utility;

// ReSharper disable once CheckNamespace
namespace Content.Server.Chat.Systems;

public sealed partial class ChatSystem
{
    [Dependency] private ChatHearingSystem _chatHearing = default!;

    private Filter SendImpairedAnnouncement(Filter filter, string message, string sender, EntityUid source, Color? colorOverride)
        => _chatHearing.SendImpairedAnnouncement(filter,
            message,
            text => Loc.GetString("chat-manager-sender-announcement-wrap-message",
                ("sender", sender),
                ("message", FormattedMessage.EscapeText(text))),
            source,
            colorOverride);
}
