using Content.Client._Starlight.Computers.RemoteControl;

// ReSharper disable CheckNamespace
namespace Content.Client.Mining;

public sealed partial class MiningOverlay
{
    private RemoteControlInterface _remoteControl = default!;

    private void InitializeStarlight()
        => _remoteControl = _entityManager.System<RemoteControlInterface>();
}
