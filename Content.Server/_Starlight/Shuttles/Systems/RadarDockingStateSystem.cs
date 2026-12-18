using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Events;
using Content.Server.Shuttles.Systems;
using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Server._Starlight.Shuttles.Systems;

public sealed partial class RadarDockingStateSystem : EntitySystem
{
    [Dependency] private ShuttleConsoleSystem _shuttleConsole = null!;

    private DockingPortStates? _cachedDockingPortStates;
    private readonly Dictionary<EntityUid, Dictionary<EntityUid, (long Version, long DeliveryId)>> _deliveries = new();
    private long _dockingPortStateVersion = 1;
    private long _dockingPortStateDeliveryId;

    /// <summary>
    /// Returns the full docking-port snapshot when the viewer has not acknowledged the current version.
    /// </summary>
    /// <param name="console">The radar console requesting the snapshot.</param>
    /// <param name="viewer">The viewer receiving the snapshot.</param>
    /// <returns>The snapshot, or <see langword="null"/> if this viewer acknowledged the current version.</returns>
    /// <remarks>
    /// When a snapshot is returned, its version and delivery ID are recorded as pending for this viewer on this console.
    /// The version is considered delivered only after a matching client acknowledgment.
    /// </remarks>
    public DockingPortStates? GetDockingPortStates(EntityUid console, EntityUid viewer)
    {
        var viewers = _deliveries.GetOrNew(console);
        if (!viewers.TryGetValue(viewer, out var delivery) || delivery.Version != _dockingPortStateVersion)
        {
            delivery = (_dockingPortStateVersion, ++_dockingPortStateDeliveryId);
            viewers[viewer] = delivery;
        }

        // A zero delivery ID means this viewer already acknowledged this version.
        if (delivery.DeliveryId == 0)
            return null;

        _cachedDockingPortStates ??= _shuttleConsole.GetDockingPortStates();
        return new DockingPortStates(_cachedDockingPortStates.Docks)
        {
            Version = delivery.Version,
            DeliveryId = delivery.DeliveryId,
        };
    }

    internal void InvalidateDockingPortStates()
    {
        _cachedDockingPortStates = null;
        _dockingPortStateVersion++;
    }

    [SubscribeLocalEvent]
    private void OnDock(DockEvent args) => InvalidateDockingPortStates();

    [SubscribeLocalEvent]
    private void OnUndock(UndockEvent args) => InvalidateDockingPortStates();

    [SubscribeLocalEvent]
    private void OnEntityRenamed(ref EntityRenamedEvent args)
    {
        if (HasComp<DockingComponent>(args.Uid))
            InvalidateDockingPortStates();
    }

    [SubscribeLocalEvent]
    private void OnDockingPortStatesAcknowledged(
        EntityUid uid,
        RadarConsoleComponent component,
        ref DockingPortStatesAcknowledgedMessage args)
    {
        if (args.UiKey is RadarConsoleUiKey.Key &&
            _deliveries.TryGetValue(uid, out var viewers) &&
            viewers.TryGetValue(args.Actor, out var delivery) &&
            delivery == (args.Version, args.DeliveryId))
            viewers[args.Actor] = (args.Version, 0);
    }

    // A new player controlling the same entity needs a fresh docking snapshot.
    [SubscribeLocalEvent]
    private void OnPlayerDetached(EntityUid uid, UserInterfaceUserComponent component, PlayerDetachedEvent args)
    {
        foreach (var console in component.OpenInterfaces.Keys)
            RemoveViewer(console, uid);
    }

    [SubscribeLocalEvent]
    private void OnRadarConsoleShutdown(EntityUid uid, RadarConsoleComponent component, ComponentShutdown args)
        => _deliveries.Remove(uid);

    [SubscribeLocalEvent]
    private void OnRadarConsoleUiClosed(Entity<RadarConsoleComponent> entity, ref BoundUIClosedEvent args)
    {
        if (args.UiKey is RadarConsoleUiKey.Key)
            RemoveViewer(entity.Owner, args.Actor);
    }

    private void RemoveViewer(EntityUid console, EntityUid viewer)
    {
        if (_deliveries.TryGetValue(console, out var viewers) && viewers.Remove(viewer) && viewers.Count == 0)
            _deliveries.Remove(console);
    }
}
