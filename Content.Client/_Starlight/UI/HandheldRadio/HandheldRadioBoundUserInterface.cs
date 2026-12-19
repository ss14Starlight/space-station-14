using Content.Shared._FarHorizons.Tools.HandheldRadio;
using Content.Shared._Starlight.Tools.HandheldRadio;
using Robust.Client.UserInterface;

namespace Content.Client._Starlight.UI.HandheldRadio;

public sealed partial class HandheldRadioBoundUserInterface : BoundUserInterface
{
    [Dependency] private IEntityManager _entManager = default!;

    [ViewVariables]
    private HandheldRadioWindow? _window;

    public HandheldRadioBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey) => IoCManager.InjectDependencies(this);

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<HandheldRadioWindow>();
        _window.Title = _entManager.GetComponent<MetaDataComponent>(Owner).EntityName;

        if (_entManager.TryGetComponent(Owner, out HandheldRadioComponent? radio))
            _window.UpdateControls(new HandheldRadioBuiState(radio));

        _window.OnChangeFrequency += frequency =>
            SendPredictedMessage(new HandheldRadioFrequencyChange(frequency));
        _window.OnMicrophoneToggled += enabled =>
            SendPredictedMessage(new HandheldRadioStateChange(HandheldRadioState.Microphone, enabled));
        _window.OnSpeakerToggled += enabled =>
            SendPredictedMessage(new HandheldRadioStateChange(HandheldRadioState.Speaker, enabled));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is HandheldRadioBuiState radio)
            _window?.UpdateControls(radio);
    }
}
