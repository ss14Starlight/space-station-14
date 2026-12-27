using Content.Shared._Starlight.Mechs.Systems;
using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Mechs.Components;

/// <summary>
/// Determines armor for mech based on facing, i.e. directional.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(SharedMechSystem))]
public sealed partial class MechArmorComponent : Component
{
    [DataField, AutoNetworkedField]
    public float FrontModifier = 0.8f;

    [DataField, AutoNetworkedField]
    public float SideModifier = 1f;

    [DataField, AutoNetworkedField]
    public float BackModifier = 1.25f;

    /// <summary>
    /// Half of the arc, in degrees.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float FrontArc = 45f;
}
