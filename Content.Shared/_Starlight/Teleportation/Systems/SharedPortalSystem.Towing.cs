using Content.Shared._FarHorizons.Towing.Components;
using Content.Shared.Teleportation.Components;
using Content.Shared.Vehicle.Components;
using Content.Shared.Vehicle.Systems;
using Robust.Shared.Map;
using Robust.Shared.Physics.Systems;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Teleportation.Systems;

public abstract partial class SharedPortalSystem
{
    [Dependency] private SharedPhysicsSystem _portalPhysics = default!;
    [Dependency] private VehicleSystem _portalVehicles = default!;

    private bool ShouldSkipPortalContact(EntityUid portal, EntityUid subject)
    {
        if (_portalVehicles.GetOccupiedVehicle(subject) is { } vehicle && Transform(subject).ParentUid == vehicle)
            return true;

        if (!TryComp<TiedComponent>(subject, out var tied) || tied.AttachedTo is not { } other)
            return false;

        if (!TryComp(other, out TransformComponent? otherTransform) || otherTransform.MapUid == null)
            return _netMan.IsClient;

        if (HasComp<PortalTimeoutComponent>(other) ||
            (GetPortalDriver(other) != null && GetPortalDriver(subject) == null))
            return true;

        return _transform.GetMapId(portal) != _transform.GetMapId(subject) ||
            !_portalPhysics.GetWorldAABB(portal).Intersects(_portalPhysics.GetWorldAABB(subject));
    }

    private EntityUid? GetPortalDriver(EntityUid uid) => TryComp<VehicleComponent>(uid, out var vehicle) ? _portalVehicles.GetOperatorOrNull((uid, vehicle)) : null;

    private void TeleportTowPartner(EntityUid portal, EntityUid subject, EntityCoordinates target)
    {
        if (!TryComp<TiedComponent>(subject, out var tied) || tied.AttachedTo is not { } other)
            return;

        var destination = _transform.ToMapCoordinates(target);
        if (TerminatingOrDeleted(other) || !TryComp(other, out TransformComponent? otherTransform) ||
            otherTransform.Anchored ||
            (otherTransform.ParentUid != otherTransform.GridUid && otherTransform.ParentUid != otherTransform.MapUid) ||
            otherTransform.MapID != destination.MapId || otherTransform.MapID != _transform.GetMapId(subject) ||
            !CanTraversePortal(portal, other))
        {
            if (tied.JointId is { } jointId)
                _joints.RemoveJoint(subject, jointId);

            return;
        }

        BreakPortalConnections(other);

        var offset = _transform.GetWorldPosition(otherTransform) - _transform.GetWorldPosition(subject);
        var position = new MapCoordinates(destination.Position + offset, destination.MapId);
        _transform.SetCoordinates(other, _transform.ToCoordinates(target.EntityId, position));
        _transform.AttachToGridOrMap(other, otherTransform);
    }
}
