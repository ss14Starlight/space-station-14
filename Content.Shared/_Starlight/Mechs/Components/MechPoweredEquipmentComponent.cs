using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Mechs.Components;

/// <summary>
/// Equipment that runs on mech's power cell.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class MechPoweredEquipmentComponent : Component;
