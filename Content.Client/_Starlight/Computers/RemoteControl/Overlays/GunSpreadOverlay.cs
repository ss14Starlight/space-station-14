using Content.Client._Starlight.Computers.RemoteControl;

// ReSharper disable CheckNamespace
namespace Content.Client.Weapons.Ranged;

public sealed partial class GunSpreadOverlay
{
    private RemoteControlInterface _remoteControl = default!;

    private void InitializeStarlight()
        => _remoteControl = _entManager.System<RemoteControlInterface>();
}
