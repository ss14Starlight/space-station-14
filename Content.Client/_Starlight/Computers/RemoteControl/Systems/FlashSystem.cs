using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared.Flash.Components;
using Robust.Shared.Player;

// ReSharper disable CheckNamespace
namespace Content.Client.Flash;

public sealed partial class FlashSystem
{
    private RemoteControlInterface _remoteControl = default!;

    private void InitializeStarlight()
    {
        _remoteControl = EntityManager.System<RemoteControlInterface>();
        _remoteControl.RemoteViewportEntityChanged += OnRemoteViewportEntityChanged;
        UpdateOverlayRegistration();
    }

    public override void Shutdown()
    {
        _remoteControl.RemoteViewportEntityChanged -= OnRemoteViewportEntityChanged;
        _overlayMan.RemoveOverlay(_overlay);
        _overlay.Reset();
        base.Shutdown();
    }

    private void OnRemoteViewportEntityChanged(EntityUid? entity)
        => UpdateOverlayRegistration();

    private void UpdateOverlayRegistration(EntityUid? excludedEntity = null)
    {
        var activeViewers = new HashSet<EntityUid>();
        foreach (var viewer in _remoteControl.GetViewportEntities())
        {
            if (viewer == excludedEntity || !HasComp<FlashedComponent>(viewer))
                continue;

            activeViewers.Add(viewer);
            _overlay.EnsureScreenCaptureForViewer(viewer);
        }

        foreach (var viewer in _remoteControl.GetViewportEntities())
        {
            if (!activeViewers.Contains(viewer))
                _overlay.RemoveViewer(viewer);
        }

        if (activeViewers.Count > 0)
            _overlayMan.AddOverlay(_overlay);
        else
        {
            _overlayMan.RemoveOverlay(_overlay);
            _overlay.Reset();
        }
    }
}
