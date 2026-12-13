using Content.Client._Starlight.Computers.RemoteControl;

// ReSharper disable CheckNamespace
namespace Content.Client.Eye.Blinding;

public sealed partial class BlurryVisionOverlay
{
    private RemoteControlInterface _remoteControl = default!;

    private void InitializeStarlight()
        => _remoteControl = _entityManager.System<RemoteControlInterface>();
}
