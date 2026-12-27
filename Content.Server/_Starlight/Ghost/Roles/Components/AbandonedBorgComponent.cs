using Content.Server.Ghost.Roles;

namespace Content.Server._Starlight.Ghost.Roles.Components;

/// <summary>
/// Marks a broken borg chassis whose player left for good.
/// The ghost role on its brain reopens once the chassis is repaired or the brain is taken out.
/// </summary>
[RegisterComponent, Access(typeof(GhostRoleSystem))]
public sealed partial class AbandonedBorgComponent : Component;
