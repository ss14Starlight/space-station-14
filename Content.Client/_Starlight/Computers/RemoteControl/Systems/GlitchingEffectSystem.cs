using System.Linq;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared._FarHorizons.VFX;
using Robust.Shared.Player;

// ReSharper disable CheckNamespace
namespace Content.Client._FarHorizons.VFX;

public sealed partial class GlitchingEffectSystem
{
    private RemoteControlInterface _remoteControl = default!;
    private bool _overlayAdded;

    private void InitializeStarlight()
    {
        _remoteControl = EntityManager.System<RemoteControlInterface>();
        _remoteControl.RemoteViewportEntityChanged += OnRemoteViewportEntityChanged;
        UpdateOverlayRegistration();
    }

    public override void Shutdown()
    {
        _remoteControl.RemoteViewportEntityChanged -= OnRemoteViewportEntityChanged;
        RemoveOverlay();
        base.Shutdown();
    }

    private void OnRemoteViewportEntityChanged(EntityUid? entity)
        => UpdateOverlayRegistration();

    private void UpdateOverlayRegistration(EntityUid? excludedEntity = null)
    {
        if (_remoteControl.GetViewportEntities().Any(viewer => viewer != excludedEntity && HasComp<GlitchingEffectComponent>(viewer)))
        {
            if (_overlayAdded) return;
            _overlayMan.AddOverlay(_overlay);
            _overlayAdded = true;

            return;
        }

        RemoveOverlay();
    }

    private void RemoveOverlay()
    {
        if (!_overlayAdded)
            return;

        _overlayMan.RemoveOverlay(_overlay);
        _overlayAdded = false;
    }
}
