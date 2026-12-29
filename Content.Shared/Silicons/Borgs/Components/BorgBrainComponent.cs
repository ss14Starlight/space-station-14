using Robust.Shared.GameStates;

namespace Content.Shared.Silicons.Borgs.Components;

/// <summary>
/// This is used for brains and mind receptacles
/// that can be inserted into a borg to transfer a mind.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(SharedBorgSystem))]
public sealed partial class BorgBrainComponent : Component
{
    [DataField]
    public bool BorgConsent = false;

    // Starlight-start
    /// <summary>
    /// The mind that was asked for borging consent, for as long as it hasn't accepted.
    /// </summary>
    [ViewVariables]
    public EntityUid? UnconfirmedMind;
    // Starlight-end
}
