using Content.Server.Ghost.Roles;
using Robust.Shared.Network;

namespace Content.Server._Starlight.Ghost.Roles.Components;

/// <summary>
/// Remembers who last left a borg chassis or borg brain, and under which name they played it.
/// </summary>
[RegisterComponent, Access(typeof(GhostRoleSystem))]
public sealed partial class FormerBorgPlayerComponent : Component
{
    [ViewVariables]
    public NetUserId? Player;

    [ViewVariables]
    public string Name = string.Empty;
}
