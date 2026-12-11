using System.Linq;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared.Drugs;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Player;

// ReSharper disable CheckNamespace
namespace Content.Client.Drugs;

public sealed partial class DrugOverlaySystem
{
    [Dependency] private StatusEffectsSystem _statusEffects = default!;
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

    private bool IsViewportEntity(EntityUid entity)
        => _remoteControl.GetViewportEntities().Any(viewer => viewer == entity);

    private void UpdateOverlayRegistration()
    {
        if (_remoteControl.GetViewportEntities().Any(viewer => _statusEffects.HasEffectComp<SeeingRainbowsStatusEffectComponent>(viewer)))
        {
            _overlayMan.AddOverlay(_overlay);
            return;
        }

        _overlayMan.RemoveOverlay(_overlay);
    }
}
