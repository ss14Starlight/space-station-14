using Content.Shared.Flash;
using Content.Shared.Flash.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;

namespace Content.Client.Flash;

public sealed partial class FlashSystem : SharedFlashSystem
{
    [Dependency] private IOverlayManager _overlayMan = default!;

    private FlashOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FlashedComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<FlashedComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<FlashedComponent, LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<FlashedComponent, LocalPlayerDetachedEvent>(OnPlayerDetached);

        _overlay = new();
        InitializeStarlight(); // Starlight
    }

    private void OnPlayerAttached(EntityUid uid, FlashedComponent component, LocalPlayerAttachedEvent args) => UpdateOverlayRegistration(); // Starlight

    private void OnPlayerDetached(EntityUid uid, FlashedComponent component, LocalPlayerDetachedEvent args)
    {
        _overlay.RemoveViewer(uid);
        UpdateOverlayRegistration(); // Starlight
    }

    private void OnInit(EntityUid uid, FlashedComponent component, ComponentInit args) => UpdateOverlayRegistration(); // Starlight

    private void OnShutdown(EntityUid uid, FlashedComponent component, ComponentShutdown args)
    {
        _overlay.RemoveViewer(uid);
        UpdateOverlayRegistration(uid); // Starlight
    }
}
