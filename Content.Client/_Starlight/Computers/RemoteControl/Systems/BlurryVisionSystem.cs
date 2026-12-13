using System.Linq;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared.Eye.Blinding.Components;
using Robust.Shared.Player;

// ReSharper disable CheckNamespace
namespace Content.Client.Eye.Blinding;

public sealed partial class BlurryVisionSystem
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
        base.Shutdown();
    }

    private void OnRemoteViewportEntityChanged(EntityUid? entity)
        => UpdateOverlayRegistration();

    private void UpdateOverlayRegistration(EntityUid? excludedEntity = null)
    {
        var active = _remoteControl.GetViewportEntities().Any(viewer => viewer != excludedEntity && HasComp<BlurryVisionComponent>(viewer));

        if (active)
            _overlayMan.AddOverlay(_overlay);
        else
            _overlayMan.RemoveOverlay(_overlay);
    }
}
