using Content.Client._Starlight.Computers.RemoteControl;
using Content.Client._Starlight.Overlay.Systems;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;

// ReSharper disable CheckNamespace
namespace Content.Client._Starlight.Overlay.Overlays;

public sealed partial class BlueNoirOverlay
{
    [Dependency] private IEntityManager _entityManager = default!;
    private RemoteControlInterface _remoteControl = default!;
    private BlueNoirOverlaySystem _overlaySystem = default!;

    private void InitializeStarlight()
    {
        _remoteControl = _entityManager.System<RemoteControlInterface>();
        _overlaySystem = _entityManager.System<BlueNoirOverlaySystem>();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
        => _remoteControl.TryGetViewportEntity(args, out var viewer) && _overlaySystem.IsActiveForViewer(viewer);
}
