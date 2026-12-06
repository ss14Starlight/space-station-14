using Content.Shared._Starlight.Antags.Vampires.Components;
using Content.Client._Starlight.Computers.RemoteControl;
using Robust.Client.Graphics;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.Antags.Vampires;

/// <summary>
/// Client system that manages the HysteriaVisionOverlay.
/// Adds/removes the overlay based on whether the local player has HysteriaVisionComponent.
/// </summary>
public sealed partial class HysteriaVisionSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlayManager = default!;
    [Dependency] private IGameTiming _timing = default!;

    private RemoteControlInterface _remoteControl = default!;
    private HysteriaVisionOverlay _overlay = default!;
    private bool _overlayAdded;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HysteriaVisionComponent, ComponentStartup>(OnHysteriaStartup);
        SubscribeLocalEvent<HysteriaVisionComponent, ComponentShutdown>(OnHysteriaShutdown);
        SubscribeLocalEvent<HysteriaVisionComponent, LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<HysteriaVisionComponent, LocalPlayerDetachedEvent>(OnPlayerDetached);

        _remoteControl = EntityManager.System<RemoteControlInterface>();
        _remoteControl.RemoteViewportEntityChanged += OnRemoteViewportEntityChanged;
        _overlay = new();
        UpdateOverlayRegistration();
    }

    public override void Shutdown()
    {
        _remoteControl.RemoteViewportEntityChanged -= OnRemoteViewportEntityChanged;
        base.Shutdown();
        RemoveOverlay();
    }

    private void OnHysteriaStartup(Entity<HysteriaVisionComponent> ent, ref ComponentStartup args)
        => UpdateOverlayRegistration();

    private void OnHysteriaShutdown(Entity<HysteriaVisionComponent> ent, ref ComponentShutdown args)
        => UpdateOverlayRegistration(ent.Owner);

    private void OnPlayerAttached(Entity<HysteriaVisionComponent> ent, ref LocalPlayerAttachedEvent args)
        => UpdateOverlayRegistration();

    private void OnPlayerDetached(Entity<HysteriaVisionComponent> ent, ref LocalPlayerDetachedEvent args)
        => UpdateOverlayRegistration();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        UpdateOverlayRegistration();
    }

    private void OnRemoteViewportEntityChanged(EntityUid? entity)
        => UpdateOverlayRegistration();

    private void UpdateOverlayRegistration(EntityUid? excludedEntity = null)
    {
        foreach (var viewer in _remoteControl.GetViewportEntities())
        {
            if (viewer == excludedEntity
                || !TryComp<HysteriaVisionComponent>(viewer, out var hysteria)
                || _timing.CurTime > hysteria.EndTime
                || hysteria.DisguiseSprites.Count == 0)
                continue;

            if (!_overlayAdded)
            {
                _overlayManager.AddOverlay(_overlay);
                _overlayAdded = true;
            }

            return;
        }

        RemoveOverlay();
    }

    private void RemoveOverlay()
    {
        if (!_overlayAdded)
            return;

        _overlayManager.RemoveOverlay(_overlay);
        _overlayAdded = false;
    }
}
