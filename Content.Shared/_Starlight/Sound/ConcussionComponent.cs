using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Sound;

/// <summary>
/// Ringing ears after a nearby blast. Muffles sounds and degrades heard speech until it fades out.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ConcussionComponent : Component
{
    public override bool SendOnlyToOwner => true;

    /// <summary>
    /// Peak strength, from 0 to 1.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public float Strength;

    [ViewVariables, AutoNetworkedField]
    public TimeSpan Start;

    /// <summary>
    /// Seconds the peak strength is held before fading.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public float Hold;

    /// <summary>
    /// Seconds it takes to fade out after the hold.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public float Fade;
}
