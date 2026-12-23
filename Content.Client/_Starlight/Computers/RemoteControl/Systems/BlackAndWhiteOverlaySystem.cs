// ReSharper disable CheckNamespace
using Content.Client._Starlight.Computers.RemoteControl;

namespace Content.Client.Overlays;

public sealed partial class BlackAndWhiteOverlaySystem
{
    protected override void OnViewersUpdated()
        => RefreshOverlayForAnyViewport(_overlayMan, _overlay);
}
