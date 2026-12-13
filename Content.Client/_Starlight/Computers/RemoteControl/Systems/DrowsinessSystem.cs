using System.Linq;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared.Drowsiness;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Player;

// ReSharper disable CheckNamespace
namespace Content.Client.Drowsiness;

public sealed partial class DrowsinessSystem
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

    private void UpdateOverlayRegistration()
    {
        if (_remoteControl.GetViewportEntities().Any(viewer => _statusEffects.HasEffectComp<DrowsinessStatusEffectComponent>(viewer)))
        {
            _overlayMan.AddOverlay(_overlay);
            return;
        }

        _overlayMan.RemoveOverlay(_overlay);
    }
}
