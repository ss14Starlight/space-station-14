using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared.Shuttles.BUIStates;

// ReSharper disable once CheckNamespace
namespace Content.Client.Shuttles.BUI;

public sealed partial class RadarConsoleBoundUserInterface
{
    private NavBoundUserInterfaceState? _pendingState;

    // The first scan can arrive before the window opens.
    private void ApplyPendingRadarUpdate()
    {
        if (_pendingState is not { } state)
            return;

        _pendingState = null;
        UpdateState(state);
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);
        if (message is not RadarConsoleUpdateMessage update)
            return;

        if (_window == null)
            _pendingState = update.State;
        else
            UpdateState(update.State);
    }
}
