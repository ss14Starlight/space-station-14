// ReSharper disable CheckNamespace
namespace Content.Client.Overlays;

public sealed partial class ThermalSightOverlaySystem
{
    protected override void OnViewersUpdated()
        => RefreshOverlayForAnyViewport(_overlayMan, _temperatureOverlay);
}
