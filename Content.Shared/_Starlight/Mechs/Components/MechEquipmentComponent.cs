using Content.Shared._Starlight.Mechs.Systems;
using Content.Shared.Whitelist;
using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Mechs.Components;

/// <summary>
/// An item that can be installed into a mech.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(SharedMechSystem))]
public sealed partial class MechEquipmentComponent : Component
{
    /// <summary>
    /// The mech this equipment is installed in.
    /// </summary>
    [AutoNetworkedField]
    public EntityUid? Mech;

    /// <summary>
    /// Which mechs accept this equipment.
    /// </summary>
    [DataField]
    public EntityWhitelist? MechWhitelist;

    /// <summary>
    /// How much time it gets to install that equipment.
    /// </summary>
    [DataField]
    public TimeSpan InstallDelay = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Defines if this equipment can be selected by the player when inside a mech.
    /// </summary>
    [DataField]
    public bool Selectable = true;
}
