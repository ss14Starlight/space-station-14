
using Robust.Shared.GameStates;

// ReSharper disable CheckNamespace
namespace Content.Shared.Movement.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
public sealed partial class MapBoundsComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), DataField, AutoNetworkedField]
    public float Radius { get; set; } = 2000f;

    [ViewVariables(VVAccess.ReadWrite), DataField, AutoNetworkedField]
    public float BaseImpulseVelocity { get; set; } = 5f;
}
