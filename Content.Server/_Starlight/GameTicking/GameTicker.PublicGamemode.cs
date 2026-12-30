using Content.Server.GameTicking.Presets;

// ReSharper disable once CheckNamespace
namespace Content.Server.GameTicking;

public sealed partial class GameTicker
{
    private GamePresetPrototype? _currentDecoy;

    private GamePresetPrototype? ActiveDecoy => CurrentPreset == null ? Decoy : _currentDecoy;

    public string? PublicGamemodeTitle
    {
        get
        {
            if ((CurrentPreset ?? Preset) is not { } preset)
                return null;

            return string.IsNullOrWhiteSpace(GamemodeNameOverride)
                ? (ActiveDecoy ?? preset).ModeTitle
                : GamemodeNameOverride;
        }
    }

    public string? GetPublicGamemodeName()
    {
        if (PublicGamemodeTitle is not { } title)
            return null;

        return Loc.TryGetString(title, out var name) ? name : title;
    }
}
