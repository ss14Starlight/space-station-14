using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared.Shuttles.BUIStates;

// ReSharper disable once CheckNamespace
namespace Content.Client.Shuttles.BUI;

public sealed partial class RadarConsoleBoundUserInterface
{
    private NavBoundUserInterfaceState? _pendingState;

    private void ApplyPendingRadarUpdate()
    {
        if (_pendingState is not { } state)
            return;

        _pendingState = null;
        UpdateState(state);
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        if (message is not RadarConsoleUpdateMessage update)
            return;

        if (_window != null)
        {
            UpdateState(update.State);
            return;
        }

        var docks = update.State.DockingPortStates ?? _pendingState?.DockingPortStates;
        _pendingState = new NavBoundUserInterfaceState(update.State.State, docks);
    }
}
