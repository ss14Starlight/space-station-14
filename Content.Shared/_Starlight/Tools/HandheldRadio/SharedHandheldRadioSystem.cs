using Content.Shared._FarHorizons.Tools.HandheldRadio;
using Content.Shared.Radio.EntitySystems;
using Content.Shared.Speech.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Tools.HandheldRadio;

public sealed partial class SharedHandheldRadioSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedRadioDeviceSystem _radioDevice = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<HandheldRadioComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<HandheldRadioComponent, BoundUIOpenedEvent>(OnUiOpened);
        SubscribeLocalEvent<HandheldRadioComponent, HandheldRadioFrequencyChange>(OnFrequencyChange);
        SubscribeLocalEvent<HandheldRadioComponent, HandheldRadioStateChange>(OnStateChange);
    }

    private void OnStartup(Entity<HandheldRadioComponent> radio, ref ComponentStartup args)
    {
        var comp = radio.Comp;
        if (comp.TuningChannel is { } channelId)
        {
            var channel = _prototypes.Index(channelId);
            var wholeFrequency = channel.Frequency / 10;
            comp.FrequencyMin = wholeFrequency;
            comp.FrequencyMax = wholeFrequency + 0.9f;
            if (!(comp.CurrentFrequency >= comp.FrequencyMin && comp.CurrentFrequency <= comp.FrequencyMax))
                comp.CurrentFrequency = channel.Frequency / 10f;

            Dirty(radio);
        }

        if (comp.MicEnabled)
            EnsureComp<ActiveListenerComponent>(radio).Range = comp.MicListeningRange;

        if (comp.SpeakerEnabled)
            _radioDevice.SetSpeakerEnabled(radio, null, true);

        UpdateAppearance(radio);
        if (comp.MicEnabled || comp.SpeakerEnabled)
            NotifyControlsChanged(radio);
    }

    private void OnUiOpened(Entity<HandheldRadioComponent> radio, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey.Equals(HandheldRadioUiKey.Key))
            UpdateUi(radio);
    }

    private void OnFrequencyChange(Entity<HandheldRadioComponent> radio, ref HandheldRadioFrequencyChange args)
    {
        var frequency = MathF.Round(args.Frequency, 1);
        var comp = radio.Comp;
        if (!float.IsFinite(frequency) ||
            frequency < comp.FrequencyMin ||
            frequency > comp.FrequencyMax ||
            frequency == comp.CurrentFrequency)
            return;

        comp.CurrentFrequency = frequency;
        Dirty(radio);
        NotifyControlsChanged(radio);
    }

    private void OnStateChange(Entity<HandheldRadioComponent> radio, ref HandheldRadioStateChange args)
    {
        switch (args.State)
        {
            case HandheldRadioState.Microphone:
                SetMicrophoneEnabled((radio.Owner, radio.Comp), args.value);
                break;
            case HandheldRadioState.Speaker:
                SetSpeakerEnabled((radio.Owner, radio.Comp), args.value);
                break;
        }
    }

    /// <summary>
    /// Enables or disables speech pickup and synchronizes the radio's appearance and open controls.
    /// </summary>
    public void SetMicrophoneEnabled(Entity<HandheldRadioComponent?> radio, bool enabled)
    {
        if (!Resolve(radio, ref radio.Comp, false))
            return;

        if (radio.Comp.MicEnabled == enabled)
            return;

        radio.Comp.MicEnabled = enabled;
        if (enabled)
            EnsureComp<ActiveListenerComponent>(radio).Range = radio.Comp.MicListeningRange;
        else
            RemCompDeferred<ActiveListenerComponent>(radio);

        UpdateAppearance(radio!);
        Dirty(radio);
        NotifyControlsChanged(radio!);
    }

    /// <summary>
    /// Enables or disables reception and synchronizes the radio's appearance and open controls.
    /// </summary>
    public void SetSpeakerEnabled(Entity<HandheldRadioComponent?> radio, bool enabled)
    {
        if (!Resolve(radio, ref radio.Comp, false))
            return;

        if (radio.Comp.SpeakerEnabled == enabled)
            return;

        radio.Comp.SpeakerEnabled = enabled;
        _radioDevice.SetSpeakerEnabled(radio, null, enabled);
        UpdateAppearance(radio!);
        Dirty(radio);
        NotifyControlsChanged(radio!);
    }

    private void UpdateAppearance(Entity<HandheldRadioComponent> radio)
    {
        var comp = radio.Comp;
        _appearance.SetData(radio, HandheldRadioVisuals.Microphone, comp.MicEnabled);
        _appearance.SetData(radio, HandheldRadioVisuals.Speaker, comp.SpeakerEnabled);

        var mode = comp.MicEnabled ? HandheldRadioMode.Talk : HandheldRadioMode.Off;
        if (comp.SpeakerEnabled)
            mode |= HandheldRadioMode.Listen;

        _appearance.SetData(radio, HandheldRadioVisuals.Mode, mode);
    }

    private void NotifyControlsChanged(Entity<HandheldRadioComponent> radio)
    {
        if (_ui.IsUiOpen(radio.Owner, HandheldRadioUiKey.Key))
            UpdateUi(radio);

        var ev = new HandheldRadioControlsChangedEvent();
        RaiseLocalEvent(radio, ref ev);
    }

    private void UpdateUi(Entity<HandheldRadioComponent> radio) =>
        _ui.SetUiState(radio.Owner, HandheldRadioUiKey.Key, new HandheldRadioBuiState(radio.Comp));
}

[ByRefEvent]
public readonly record struct HandheldRadioControlsChangedEvent;

[Flags, Serializable, NetSerializable]
public enum HandheldRadioMode : byte
{
    Off = 0,
    Talk = 1,
    Listen = 2,
    Both = Talk | Listen,
}

[Serializable, NetSerializable]
public sealed class HandheldRadioBuiState(HandheldRadioComponent radio) : BoundUserInterfaceState
{
    public readonly float Frequency = radio.CurrentFrequency;
    public readonly float FrequencyMin = radio.FrequencyMin;
    public readonly float FrequencyMax = radio.FrequencyMax;
    public readonly bool MicEnabled = radio.MicEnabled;
    public readonly bool SpeakerEnabled = radio.SpeakerEnabled;
}
