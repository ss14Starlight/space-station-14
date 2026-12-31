using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._FarHorizons.Tools.HandheldRadio;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class HandheldRadioComponent : Component
{
    /// <summary>
    /// Lowest selectable frequency in displayed units. Overridden by <see cref="TuningChannel"/> when set.
    /// </summary>
    [DataField("frequencyMin")]
    public float ConfiguredFrequencyMin = 80.0f;

    /// <summary>
    /// Highest selectable frequency in displayed units. Overridden by <see cref="TuningChannel"/> when set.
    /// </summary>
    [DataField("frequencyMax")]
    public float ConfiguredFrequencyMax = 140.0f;

    /// <summary>
    /// The saved tuning in displayed units, such as 148.9. Defaults to the radio's default frequency.
    /// </summary>
    [DataField("currentFrequency"), AutoNetworkedField]
    public float? TunedFrequency;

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
