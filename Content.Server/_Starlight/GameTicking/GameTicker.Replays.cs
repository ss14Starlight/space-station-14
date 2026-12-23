using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Value;

// ReSharper disable once CheckNamespace
namespace Content.Server.GameTicking;

public sealed partial class GameTicker
{
    private string? _replayCardsText;

    private void WriteReplayCardsMetadata(MappingDataNode metadata)
    {
        metadata["roundEndCardsText"] = new ValueDataNode(_replayCardsText);

        if (!string.IsNullOrEmpty(_replayCardsText))
            metadata["roundEndText"] = new ValueDataNode($"{_replayRoundText}\n{Loc.GetString("cards")}\n{_replayCardsText}");
    }
}
