using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Revenant.Components;

/// <summary>
/// This is used for tracking lights that are overloaded
/// and are about to zap a player.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class RevenantOverloadedLightsComponent : Component
{
    // Starlight-edit: removed Target, lights zap everyone nearby

    [ViewVariables(VVAccess.ReadWrite)]
    public float Accumulator = 0;

    [ViewVariables(VVAccess.ReadWrite)]
    public float ZapDelay = 2f; // Starlight-edit

    [ViewVariables(VVAccess.ReadWrite)]
    public float ZapRange = 2f; // Starlight-edit

    [DataField]
    public EntProtoId ZapBeamEntityId = "LightningRevenantOverload"; // Starlight-edit

    public float? OriginalEnergy;
    // Starlight-edit: removed OriginalEnabled
}
