using System.Diagnostics.CodeAnalysis;
using Content.Client._Starlight.Computers.RemoteControl;

// ReSharper disable CheckNamespace
namespace Content.Client.Overlays;

public sealed partial class CP14BasePostProcessOverlay
{
    private RemoteControlInterface? _remoteControl;

    private bool TryGetRemoteControl([NotNullWhen(true)] out RemoteControlInterface? remoteControl)
    {
        if (_remoteControl is { } current)
        {
            remoteControl = current;
            return true;
        }

        if (!_entityManager.TrySystem(out remoteControl))
            return false;

        _remoteControl = remoteControl;
        return true;
    }
}
