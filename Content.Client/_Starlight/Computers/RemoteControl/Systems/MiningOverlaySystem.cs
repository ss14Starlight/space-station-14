using System.Linq;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared.Mining.Components;
using Robust.Shared.Player;

// ReSharper disable CheckNamespace
namespace Content.Client.Mining;

public sealed partial class MiningOverlaySystem
{
    private RemoteControlInterface _remoteControl = default!;

    private void InitializeStarlight()
    {
        _remoteControl = EntityManager.System<RemoteControlInterface>();
        _remoteControl.RemoteViewportEntityChanged += OnRemoteViewportEntityChanged;
        RefreshOverlay();
    }

    public override void Shutdown()
    {
        _remoteControl.RemoteViewportEntityChanged -= OnRemoteViewportEntityChanged;
        _overlayMan.RemoveOverlay(_overlay);
        base.Shutdown();
    }

    private void OnRemoteViewportEntityChanged(EntityUid? entity)
        => RefreshOverlay();

    private void RefreshOverlay(EntityUid? excludedEntity = null)
    {
        if (_remoteControl.GetViewportEntities().Any(viewer => viewer != excludedEntity && HasComp<MiningScannerViewerComponent>(viewer)))
        {
            if (!_overlayMan.HasOverlay<MiningOverlay>())
                _overlayMan.AddOverlay(_overlay);
            return;
        }

        _overlayMan.RemoveOverlay(_overlay);
    }
}
