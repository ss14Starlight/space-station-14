using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Content.Server.Shuttles.Systems;

public sealed partial class RadarConsoleSystem
{
    private readonly List<EntityUid> _viewerBuffer = new();

    // Reopening the scanner doesn't reset its refresh timer.
    private bool RadarUpdateDue(EntityUid uid, RadarConsoleComponent component)
        => component.LastInterfaceUpdateTime + _activeUpdateInterval < _timing.CurTime &&
           _uiSystem.IsUiOpen(uid, RadarConsoleUiKey.Key);

    private bool TryGetRadarViewers(EntityUid uid, out List<EntityUid> viewers)
    {
        viewers = _viewerBuffer;
        viewers.Clear();
        foreach (var actor in _uiSystem.GetActors(uid, RadarConsoleUiKey.Key))
        {
            if (HasComp<ActorComponent>(actor))
                viewers.Add(actor);
        }

        return viewers.Count > 0;
    }

    private void SendRadarState(EntityUid uid, List<EntityUid> viewers, NavInterfaceState state)
    {
        foreach (var viewer in viewers)
        {
            var docks = _radarDockingStateSystem.GetDockingPortStates(uid, viewer);
            var update = new NavBoundUserInterfaceState(state, docks);
            _uiSystem.ServerSendUiMessage(uid, RadarConsoleUiKey.Key, new RadarConsoleUpdateMessage(update), viewer);
        }
    }
}
