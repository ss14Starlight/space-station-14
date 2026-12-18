// ReSharper disable CheckNamespace

using Content.Shared._Starlight.Shuttles.BUIStates;

namespace Content.Client.Shuttles.BUI;

public sealed partial class RadarConsoleBoundUserInterface
{
    private RadarConsoleUpdateMessage? _pendingUpdate;

    // The first scan can arrive before the window opens.
    private void ApplyPendingRadarUpdate()
    {
        if (_pendingUpdate is not { } update)
            return;

        _pendingUpdate = null;
        UpdateState(update.State);
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);
        if (message is not RadarConsoleUpdateMessage update)
            return;

        if (_window == null)
            _pendingUpdate = update;
        else
            UpdateState(update.State);
    }
}
