using Content.Shared.Radio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._FarHorizons.Tools.HandheldRadio;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class HandheldRadioComponent : Component
{
    /// <summary>
    /// Optional channel that limits tuning to its whole-number band, such as 208.0 to 208.9.
    /// The radio starts on this channel if its configured frequency is outside the band.
    /// </summary>
    [DataField]
    public ProtoId<RadioChannelPrototype>? TuningChannel;

    /// <summary>
    /// Lowest selectable frequency in displayed units. Overridden by <see cref="TuningChannel"/> when set.
    /// </summary>
    [DataField]
    public float FrequencyMin = 80.0f;

    /// <summary>
    /// Highest selectable frequency in displayed units. Overridden by <see cref="TuningChannel"/> when set.
    /// </summary>
    [DataField]
    public float FrequencyMax = 140.0f;

    /// <summary>
    /// The tuned frequency as displayed, such as 148.9. Channel prototypes store it as integer tenths, such as 1489.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float CurrentFrequency = 88.3f;

    /// <summary>
    /// Whether the microphone transmits nearby speech.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool MicEnabled = false;

    /// <summary>
    /// Whether the speaker plays incoming radio traffic.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool SpeakerEnabled = false;

    /// <summary>
    /// Maximum distance in tiles at which the microphone picks up speech.
    /// </summary>
    [DataField]
    public float MicListeningRange = 1.5f;

    /// <summary>
    /// Whether the radio can receive private-frequency traffic from handhelds on other maps.
    /// </summary>
    [DataField]
    public bool RecievesFromAnyMap = false;
}

[Serializable, NetSerializable]
public sealed class HandheldRadioFrequencyChange(float frequency) : BoundUserInterfaceMessage
{
    public float Frequency { get; } = frequency;
}

[Serializable, NetSerializable]
public sealed class HandheldRadioStateChange(HandheldRadioState state, bool value) : BoundUserInterfaceMessage
{
    public HandheldRadioState State { get; } = state;
    public bool value { get; } = value;
}

public enum HandheldRadioState {
    Microphone,
    Speaker
}

[Serializable, NetSerializable]
public enum HandheldRadioUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public enum HandheldRadioVisuals
{
    Microphone,
    Speaker,
    Mode, // Starlight
}
