using Content.Shared.Eui;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.GhostTheme;

[NetSerializable, Serializable]
public sealed class ThemeState(List<FormattedMessage> tooltips, bool available)
{
    public List<FormattedMessage> Tooltips { get; set; } = tooltips;
    public bool Available { get; set; } = available;
}

[NetSerializable, Serializable]
public sealed class GhostThemeEuiState : EuiStateBase
{
    public Dictionary<string, ThemeState> ThemeStates { get; set; } = [];
}
[NetSerializable, Serializable]
public sealed class GhostThemeOpenedEvent : EntityEventArgs
{
}

[Serializable, NetSerializable]
public sealed class GhostThemeSelectedMessage : EuiMessageBase
{
    public readonly string ID;

    public GhostThemeSelectedMessage(string id)
    {
        ID = id;
    }
}

[Serializable, NetSerializable]
public sealed class GhostThemeColorSelectedMessage : EuiMessageBase
{
    public readonly Color Color;

    public GhostThemeColorSelectedMessage(Color color)
    {
        Color = color;
    }
}
