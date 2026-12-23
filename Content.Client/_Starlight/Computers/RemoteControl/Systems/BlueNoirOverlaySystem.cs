// ReSharper disable CheckNamespace
namespace Content.Client._Starlight.Overlay.Systems;

public sealed partial class BlueNoirOverlaySystem
{
    protected override void OnViewersUpdated()
        => RefreshOverlayForAnyViewport(_overlayMan, _overlay);
}
