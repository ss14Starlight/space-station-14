using Content.Shared._Starlight.Mechs.Systems;
using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Mechs.Components;

/// <summary>
/// Added to the entity currently piloting a mech.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(SharedMechSystem))]
public sealed partial class MechPilotComponent : Component
{
    [AutoNetworkedField]
    public EntityUid Mech;
}
