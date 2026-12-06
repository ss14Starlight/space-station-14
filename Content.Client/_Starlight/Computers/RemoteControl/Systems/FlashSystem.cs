using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared.Flash.Components;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Player;

// ReSharper disable CheckNamespace
namespace Content.Client.Flash;

public sealed partial class FlashSystem
{
    private RemoteControlInterface _remoteControl = default!;
    private StatusEffectsSystem _statusEffects = default!;

    private void InitializeStarlight()
    {
        _remoteControl = EntityManager.System<RemoteControlInterface>();
        _statusEffects = EntityManager.System<StatusEffectsSystem>();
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

    [SubscribeLocalEvent]
    private void OnStatusEffectApplied(Entity<FlashedComponent> ent, ref StatusEffectAppliedEvent args)
        => UpdateOverlayRegistration();

    [SubscribeLocalEvent]
    private void OnStatusEffectRemoved(Entity<FlashedComponent> ent, ref StatusEffectRemovedEvent args)
    {
        _overlay.RemoveViewer(args.Target);
        UpdateOverlayRegistration(args.Target);
    }

    [SubscribeLocalEvent]
    private void OnLocalPlayerAttached(LocalPlayerAttachedEvent args)
        => UpdateOverlayRegistration();

    [SubscribeLocalEvent]
    private void OnLocalPlayerDetached(LocalPlayerDetachedEvent args)
    {
        _overlay.RemoveViewer(args.Entity);
        UpdateOverlayRegistration(args.Entity);
    }

    private void UpdateOverlayRegistration(EntityUid? excludedEntity = null)
    {
        var activeViewers = new HashSet<EntityUid>();
        foreach (var viewer in _remoteControl.GetViewportEntities())
        {
            if (viewer == excludedEntity || !_statusEffects.TryGetTime(viewer, FlashedKey, out _))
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
