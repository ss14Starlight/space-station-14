using Content.Client._Starlight.Computers.RemoteControl;

// ReSharper disable CheckNamespace
namespace Content.Client.DoAfter;

public sealed partial class DoAfterOverlay
{
    private RemoteControlInterface _remoteControl = default!;

    private void InitializeStarlight()
        => _remoteControl = _entManager.System<RemoteControlInterface>();
}
