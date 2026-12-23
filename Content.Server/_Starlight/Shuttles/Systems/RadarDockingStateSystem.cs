using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Events;
using Content.Server.Shuttles.Systems;
using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Player;

namespace Content.Server._Starlight.Shuttles.Systems;

public sealed partial class RadarDockingStateSystem : EntitySystem
{
    [Dependency] private ShuttleConsoleSystem _shuttleConsole = null!;

    private DockingPortStates? _cachedDockingPortStates;
    private readonly Dictionary<EntityUid, Dictionary<EntityUid, long>> _lastSentDockingPortStateVersions = new();
    private long _dockingPortStateVersion = 1;

    /// <summary>
    /// Returns the full docking-port snapshot when the viewer has not received the current version.
    /// </summary>
    public DockingPortStates? GetDockingPortStates(EntityUid console, EntityUid viewer)
    {
        if (!_lastSentDockingPortStateVersions.TryGetValue(console, out var viewers))
            _lastSentDockingPortStateVersions[console] = viewers = new();

        if (viewers.TryGetValue(viewer, out var version) && version == _dockingPortStateVersion)
            return null;

        _cachedDockingPortStates ??= _shuttleConsole.GetDockingPortStates();
        viewers[viewer] = _dockingPortStateVersion;
        return new DockingPortStates(_cachedDockingPortStates.Docks);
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
    private void OnRadarConsoleShutdown(EntityUid uid, RadarConsoleComponent component, ComponentShutdown args) =>
        _lastSentDockingPortStateVersions.Remove(uid);

    [SubscribeLocalEvent]
    private void OnRadarConsoleUiOpened(Entity<RadarConsoleComponent> entity, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey is not (RadarConsoleUiKey and RadarConsoleUiKey.Key))
            return;

        RemoveViewer(entity.Owner, args.Actor);
    }

    [SubscribeLocalEvent]
    private void OnRadarConsoleUiClosed(Entity<RadarConsoleComponent> entity, ref BoundUIClosedEvent args)
    {
        if (args.UiKey is not (RadarConsoleUiKey and RadarConsoleUiKey.Key))
            return;

        RemoveViewer(entity.Owner, args.Actor);
    }

    [SubscribeLocalEvent]
    private void OnPlayerDetached(EntityUid uid, UserInterfaceUserComponent component, PlayerDetachedEvent args)
    {
        foreach (var (console, keys) in component.OpenInterfaces)
        {
            if (keys.Contains(RadarConsoleUiKey.Key))
                RemoveViewer(console, uid);
        }
    }

    private void RemoveViewer(EntityUid console, EntityUid viewer)
    {
        if (_lastSentDockingPortStateVersions.TryGetValue(console, out var viewers) &&
            viewers.Remove(viewer) &&
            viewers.Count == 0)
            _lastSentDockingPortStateVersions.Remove(console);
    }
}
