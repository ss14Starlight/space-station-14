using Content.Server.Ghost.Roles;

namespace Content.Server._Starlight.Ghost.Roles.Components;

/// <summary>
/// Marks a broken borg chassis that nobody plays, whose brain would otherwise be offered as a ghost role.
/// The role opens once the chassis is repaired or the brain is taken out.
/// </summary>
[RegisterComponent, Access(typeof(GhostRoleSystem))]
public sealed partial class AbandonedBorgComponent : Component;
