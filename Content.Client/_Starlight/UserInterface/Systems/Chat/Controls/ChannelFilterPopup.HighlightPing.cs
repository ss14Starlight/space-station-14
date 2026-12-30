using Content.Shared._Starlight.CCVar;
using static Robust.Client.UserInterface.Controls.BaseButton;

// ReSharper disable once CheckNamespace
namespace Content.Client.UserInterface.Systems.Chat.Controls;

public sealed partial class ChannelFilterPopup
{
    private void InitializeHighlightPing()
    {
        HighlightPingCheckBox.OnToggled += OnHighlightPingToggled;
        _cfg.OnValueChanged(StarlightCCVars.ChatHighlightPing, OnHighlightPingCVarChanged, true);
    }

    private void ShutdownHighlightPing()
        => _cfg.UnsubValueChanged(StarlightCCVars.ChatHighlightPing, OnHighlightPingCVarChanged);

    private void OnHighlightPingToggled(ButtonToggledEventArgs args)
    {
        _cfg.SetCVar(StarlightCCVars.ChatHighlightPing, args.Pressed);
        _cfg.SaveToFile();
    }

    private void OnHighlightPingCVarChanged(bool value)
        => HighlightPingCheckBox.Pressed = value;
}
