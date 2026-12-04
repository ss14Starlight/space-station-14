using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Sound;

/// <summary>
/// Permanent hearing damage, usually given by a trait. Degrades the chat messages the entity hears and muffles world sounds.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class HearingLossComponent : Component
{
    public override bool SendOnlyToOwner => true;

    /// <summary>
    /// How much of nearby speech is lost, from 0 (hears everything) to 1 (hears nothing).
    /// </summary>
    [DataField]
    public float SpeechLoss;

    /// <summary>
    /// How much of radio and announcements is lost, from 0 to 1.
    /// </summary>
    [DataField]
    public float DeviceLoss;

    /// <summary>
    /// Whether whispers are too quiet to be heard at all.
    /// </summary>
    [DataField]
    public bool BlockWhispers;

    /// <summary>
    /// Extra occlusion applied to world sounds.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float SoundOcclusion;

    /// <summary>
    /// Extra occlusion applied to ambience, kept lower than <see cref="SoundOcclusion"/> so the station does not go silent.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float AmbienceOcclusion;
}
