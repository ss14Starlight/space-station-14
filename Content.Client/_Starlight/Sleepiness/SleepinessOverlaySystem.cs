using Content.Shared._Starlight.Sleepiness.Components;
using Content.Shared.StatusEffectNew;
using Robust.Client.Graphics;
using Content.Client._Starlight.Computers.RemoteControl;
using System.Linq;

namespace Content.Client._Starlight.Sleepiness;

public sealed partial class SleepinessOverlaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlayManager = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    private RemoteControlInterface _remoteControl = default!; // Starlight
    private SleepinessOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();
        _remoteControl = EntityManager.System<RemoteControlInterface>();
        _remoteControl.RemoteViewportEntityChanged += OnRemoteViewportEntityChanged;
        _overlay = new SleepinessOverlay();
        UpdateOverlayRegistration();
    }

    public override void Shutdown()
    {
        _remoteControl.RemoteViewportEntityChanged -= OnRemoteViewportEntityChanged;
        _overlay.Reset();
        _overlayManager.RemoveOverlay(_overlay);

        base.Shutdown();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateOverlayRegistration();
    }

    private void OnRemoteViewportEntityChanged(EntityUid? entity)
        => UpdateOverlayRegistration();

    private void UpdateOverlayRegistration()
    {
        if (_remoteControl.GetViewportEntities().Any(viewer => _statusEffects.TryGetEffectsEndTimeWithComp<SleepinessStatusEffectComponent>(viewer, out _)))
        {
            _overlayManager.AddOverlay(_overlay);
            return;
        }

        if (_overlay.IsAtRest)
            _overlayManager.RemoveOverlay(_overlay);
    }
}
