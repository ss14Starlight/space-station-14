using Robust.Shared.GameStates;

namespace Content.Shared.Lube;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]  // Starlight, add NetworkedComponent
public sealed partial class LubedComponent : Component
{
    [DataField("slipsLeft"), ViewVariables(VVAccess.ReadWrite)]
    [AutoNetworkedField] // Starlight
    public int SlipsLeft;

    [DataField("slipStrength"), ViewVariables(VVAccess.ReadWrite)]
    [AutoNetworkedField]  // Starlight
    public int SlipStrength;
}
