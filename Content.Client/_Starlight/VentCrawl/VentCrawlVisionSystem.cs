using Content.Client.SubFloor;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared._Starlight.VentCrawl.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;

namespace Content.Client._Starlight.VentCrawl;

public sealed partial class VentCrawlSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IOverlayManager _overlayManager = default!;
    [Dependency] private SubFloorHideSystem _subFloorHideSystem = default!;

    private RemoteControlInterface _remoteControl = default!;
    private VentCrawPipeOverlay? _pipeOverlay;

    public override void Initialize()
    {
        base.Initialize();

        _remoteControl = EntityManager.System<RemoteControlInterface>();
        _remoteControl.RemoteViewportEntityChanged += OnRemoteViewportEntityChanged;
        _pipeOverlay = new VentCrawPipeOverlay();
    }

    public override void Shutdown()
    {
        _remoteControl.RemoteViewportEntityChanged -= OnRemoteViewportEntityChanged;
        if (_pipeOverlay != null)
            _overlayManager.RemoveOverlay(_pipeOverlay);

        if (_subFloorHideSystem.ShowVentPipe)
            _subFloorHideSystem.ShowVentPipe = false;

        base.Shutdown();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        RefreshOverlay();
    }

    private void OnRemoteViewportEntityChanged(EntityUid? entity)
        => RefreshOverlay();

    private void RefreshOverlay()
    {
        var anyViewerInTube = false;
        foreach (var viewer in _remoteControl.GetViewportEntities())
        {
            if (!TryComp<VentCrawlerComponent>(viewer, out var ventCrawler) || !ventCrawler.InTube)
                continue;

            anyViewerInTube = true;
            break;
        }

        if (_pipeOverlay != null && _overlayManager.HasOverlay<VentCrawPipeOverlay>() != anyViewerInTube)
        {
            if (anyViewerInTube)
                _overlayManager.AddOverlay(_pipeOverlay);
            else
                _overlayManager.RemoveOverlay(_pipeOverlay);
        }

        var localInTube = _player.LocalSession?.AttachedEntity is { } localEntity
                          && TryComp<VentCrawlerComponent>(localEntity, out var localVentCrawler)
                          && localVentCrawler.InTube;
        if (_subFloorHideSystem.ShowVentPipe != localInTube)
            _subFloorHideSystem.ShowVentPipe = localInTube;
    }
}
