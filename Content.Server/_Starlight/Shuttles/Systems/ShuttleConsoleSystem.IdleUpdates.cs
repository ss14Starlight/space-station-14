using Content.Server.Shuttles.Components;
using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Systems;

// ReSharper disable once CheckNamespace
namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleConsoleSystem
{
    private void OnConsoleUIOpened(EntityUid uid, ShuttleConsoleComponent component, BoundUIOpenedEvent args)
    {
        DockingInterfaceState? dockState = null;
        DockingPortStates? dockingPortStates = null;
        UpdateState(uid, ref dockState, ref dockingPortStates);
    }
}
