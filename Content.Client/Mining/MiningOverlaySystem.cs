using Content.Shared.Mining.Components;
using Robust.Client.Graphics;
using Robust.Shared.Player;

namespace Content.Client.Mining;

/// <summary>
/// This handles the lifetime of the <see cref="MiningOverlay"/> for a given entity.
/// </summary>
public sealed partial class MiningOverlaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlayMan = default!;

    private MiningOverlay _overlay = default!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        SubscribeLocalEvent<MiningScannerViewerComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<MiningScannerViewerComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<MiningScannerViewerComponent, LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<MiningScannerViewerComponent, LocalPlayerDetachedEvent>(OnPlayerDetached);

        _overlay = new();
        InitializeStarlight(); // Starlight
    }

    private void OnPlayerAttached(Entity<MiningScannerViewerComponent> ent, ref LocalPlayerAttachedEvent args)
        => RefreshOverlay(); // Starlight

    private void OnPlayerDetached(Entity<MiningScannerViewerComponent> ent, ref LocalPlayerDetachedEvent args)
        => RefreshOverlay(); // Starlight

    private void OnInit(Entity<MiningScannerViewerComponent> ent, ref ComponentInit args)
        => RefreshOverlay(); // Starlight

    private void OnShutdown(Entity<MiningScannerViewerComponent> ent, ref ComponentShutdown args)
        => RefreshOverlay(ent.Owner); // Starlight
}
