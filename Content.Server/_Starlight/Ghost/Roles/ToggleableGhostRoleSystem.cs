using Content.Server.Ghost.Roles.Components;
using Content.Shared.Mind;

// ReSharper disable CheckNamespace
namespace Content.Server.Ghost.Roles;

public sealed partial class ToggleableGhostRoleSystem
{
    /// <summary>
    /// Switches the entity on, as if a player had used it in hand.
    /// </summary>
    public void StartSearching(Entity<ToggleableGhostRoleComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;

        UpdateAppearance(ent, ToggleableGhostRoleStatus.Searching);
        ActivateGhostRole(ent);
    }
}
