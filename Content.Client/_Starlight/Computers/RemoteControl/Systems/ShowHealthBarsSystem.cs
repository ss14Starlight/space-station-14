// ReSharper disable CheckNamespace
namespace Content.Client.Overlays;

public sealed partial class ShowHealthBarsSystem
{
    protected override void OnViewersUpdated()
        => RefreshOverlayForAnyViewport(_overlayMan, _overlay);

    public override void Shutdown()
    {
        _overlayMan.RemoveOverlay(_overlay);
        base.Shutdown();
    }
}
