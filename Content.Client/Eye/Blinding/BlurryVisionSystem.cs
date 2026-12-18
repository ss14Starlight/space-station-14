using Content.Shared.Eye.Blinding.Components;
using Robust.Client.Graphics;
using Robust.Shared.Player;

namespace Content.Client.Eye.Blinding;

public sealed partial class BlurryVisionSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlayMan = default!;
    private BlurryVisionOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BlurryVisionComponent, ComponentInit>(OnBlurryInit);
        SubscribeLocalEvent<BlurryVisionComponent, ComponentShutdown>(OnBlurryShutdown);

        SubscribeLocalEvent<BlurryVisionComponent, LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<BlurryVisionComponent, LocalPlayerDetachedEvent>(OnPlayerDetached);

        _overlay = new();
        InitializeStarlight(); // Starlight
    }

    private void OnPlayerAttached(EntityUid uid, BlurryVisionComponent component, LocalPlayerAttachedEvent args)
        => UpdateOverlayRegistration(); // Starlight

    private void OnPlayerDetached(EntityUid uid, BlurryVisionComponent component, LocalPlayerDetachedEvent args)
        => UpdateOverlayRegistration(); // Starlight

    private void OnBlurryInit(EntityUid uid, BlurryVisionComponent component, ComponentInit args)
        => UpdateOverlayRegistration(); // Starlight

    private void OnBlurryShutdown(EntityUid uid, BlurryVisionComponent component, ComponentShutdown args)
        => UpdateOverlayRegistration(uid); // Starlight
}
