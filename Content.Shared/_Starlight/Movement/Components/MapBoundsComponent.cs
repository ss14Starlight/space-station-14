using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Movement.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
public sealed partial class MapBoundsComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), DataField, AutoNetworkedField]
    public float Radius { get; set; } = 2000f;

    /// <summary>
    /// Multiplies the distance outside the bounds into a target return speed.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite), DataField, AutoNetworkedField]
    public float BaseImpulseVelocity { get; set; } = 5f;

    /// <summary>
    /// Maximum inward speed applied by the bounds correction, in meters per second.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite), DataField]
    public float MaxReturnVelocity { get; set; } = 20f;

    /// <summary>
    /// Maximum acceleration applied by the bounds correction, in meters per second squared.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite), DataField]
    public float MaxReturnAcceleration { get; set; } = 10f;
}
