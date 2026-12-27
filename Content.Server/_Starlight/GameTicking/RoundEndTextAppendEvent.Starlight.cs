// ReSharper disable once CheckNamespace
namespace Content.Server.GameTicking;

public sealed partial class RoundEndTextAppendEvent
{
    public string CardsText { get; set; } = string.Empty;
}
