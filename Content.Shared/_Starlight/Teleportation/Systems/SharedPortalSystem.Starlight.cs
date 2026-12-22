using Content.Shared.Movement.Pulling.Components;
using Content.Shared._Moffstation.Teleportation.Components;
using Content.Shared.Teleportation.Components;
using Content.Shared.Weapons.Misc;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Teleportation.Systems;

public abstract partial class SharedPortalSystem : EntitySystem
{
    [Dependency] private EntityQuery<PortalBlacklistComponent> _portalBlacklistQuery; // Moffstation - Portal Blacklist

    private bool CanTraversePortal(EntityUid portal, EntityUid subject)
    {
        var ev = new OnAttemptPortalEvent(subject);
        RaiseLocalEvent(portal, ev);
        return !ev.Cancelled && !_portalBlacklistQuery.HasComp(subject);
    }

    private void BreakPortalConnections(EntityUid subject)
    {
        BreakPortalJoints(subject);
        if (GetPortalDriver(subject) is { } driver)
            BreakPortalJoints(driver);
    }

    private void BreakPortalJoints(EntityUid subject)
    {
        if (TryComp<PullableComponent>(subject, out var pullable) && pullable.BeingPulled)
            _pulling.TryStopPull(subject, pullable);

        if (TryComp<PullerComponent>(subject, out var pullerComp)
            && TryComp<PullableComponent>(pullerComp.Pulling, out var subjectPulling))
        {
            _pulling.TryStopPull(pullerComp.Pulling.Value, subjectPulling);
        }

        _joints.RemoveJoint(subject, SharedGrapplingGunSystem.GrapplingJoint);
    }
}
