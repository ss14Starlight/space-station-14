using System.Linq;
using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared.Shuttles.BUIStates;
using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Content.Server.Shuttles.Systems;

public sealed partial class RadarConsoleSystem
{
    private readonly List<EntityUid> _viewerBuffer = new();

    private bool TryGetRadarViewers(EntityUid uid, out List<EntityUid> viewers)
    {
        viewers = _viewerBuffer;
        viewers.Clear();
        viewers.AddRange(_uiSystem.GetActors(uid, RadarConsoleUiKey.Key).Where(HasComp<ActorComponent>));

        return viewers.Count > 0;
    }

    private void SendRadarState(EntityUid uid, List<EntityUid> viewers, NavInterfaceState state)
    {
        foreach (var actor in viewers)
        {
            var docks = _radarDockingStateSystem.GetDockingPortStates(uid, actor);
            var update = new NavBoundUserInterfaceState(state, docks);
            _uiSystem.ServerSendUiMessage( uid, RadarConsoleUiKey.Key, new RadarConsoleUpdateMessage(update), actor);
        }
    }
}
