using Content.Client._Starlight.Nutrition.Overlays;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared._Starlight.Nutrition.Components;
using Robust.Client.Graphics;
using Robust.Shared.Player;

namespace Content.Client._Starlight.Nutrition.EntitySystems;

public sealed partial class StarvationSystem : EntitySystem
{
    private StarvationVignetteOverlay _vignette = default!;
    [Dependency] private IOverlayManager _overlayMan = default!;
    private RemoteControlInterface _remoteControl = default!;

    public override void Initialize()
    {
        base.Initialize();
        _vignette = new StarvationVignetteOverlay();
        _remoteControl = EntityManager.System<RemoteControlInterface>();
        _remoteControl.RemoteViewportEntityChanged += OnRemoteViewportEntityChanged;
    }

    public override void Shutdown()
    {
        _remoteControl.RemoteViewportEntityChanged -= OnRemoteViewportEntityChanged;
        _overlayMan.RemoveOverlay(_vignette);
        base.Shutdown();
    }

    [SubscribeLocalEvent]
    private void OnStarvationStartup(Entity<StarvationComponent> ent, ref ComponentStartup args)
        => UpdateOverlayRegistration();

    [SubscribeLocalEvent]
    private void OnStarvationShutdown(Entity<StarvationComponent> ent, ref ComponentShutdown args)
        => UpdateOverlayRegistration(ent.Owner);

    [SubscribeLocalEvent]
    private void OnLocalPlayerAttached(LocalPlayerAttachedEvent ev)
        => UpdateOverlayRegistration();

    [SubscribeLocalEvent]
    private void OnLocalPlayerDetached(LocalPlayerDetachedEvent ev)
        => UpdateOverlayRegistration();

    private void OnRemoteViewportEntityChanged(EntityUid? entity)
        => UpdateOverlayRegistration();

    private void UpdateOverlayRegistration(EntityUid? excludedEntity = null)
    {
        foreach (var viewer in _remoteControl.GetViewportEntities())
        {
            if (viewer == excludedEntity || !HasComp<StarvationComponent>(viewer))
                continue;

            _overlayMan.AddOverlay(_vignette);
            return;
        }

        _overlayMan.RemoveOverlay(_vignette);
    }
}
