using Content.Client._Starlight.Computers.RemoteControl;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;

// ReSharper disable CheckNamespace
namespace Content.Client.Overlays;

public sealed partial class NoirOverlay
{
    [Dependency] private IEntityManager _entityManager = default!;
    private RemoteControlInterface _remoteControl = default!;
    private NoirOverlaySystem _overlaySystem = default!;

    private void InitializeStarlight()
    {
        _remoteControl = _entityManager.System<RemoteControlInterface>();
        _overlaySystem = _entityManager.System<NoirOverlaySystem>();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
        => _remoteControl.TryGetViewportEntity(args, out var viewer) && _overlaySystem.IsActiveForViewer(viewer);
}
