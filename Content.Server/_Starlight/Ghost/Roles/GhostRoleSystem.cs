using Content.Server.Ghost.Roles.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;

// ReSharper disable CheckNamespace
namespace Content.Server.Ghost.Roles;

public sealed partial class GhostRoleSystem
{
    private bool IsNonAliveTakeover(EntityUid uid)
    {
        if (!HasComp<GhostTakeoverAvailableComponent>(uid)
            || !TryComp<MobStateComponent>(uid, out var mobState)
            || mobState.CurrentState == MobState.Alive)
            return false;

        Log.Debug($"Skipped registering ghost role on {ToPrettyString(uid)}: mob state is {mobState.CurrentState}");
        return true;
    }

    private void RecordOfferOnce(Entity<GhostRoleComponent> role)
    {
        if (role.Comp.OfferRecorded)
            return;

        role.Comp.OfferRecorded = true;
        _roundStatistics.RecordGhostRoleOffered(role);
    }
}
