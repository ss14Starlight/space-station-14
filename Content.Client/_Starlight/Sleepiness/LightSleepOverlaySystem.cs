using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared._Starlight.Sleepiness.Systems;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.Sleepiness;

public sealed partial class LightSleepOverlaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlayManager = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private LightSleepSystem _lightSleep = default!;
    [Dependency] private IGameTiming _timing = default!;

    private RemoteControlInterface _remoteControl = default!;
    private LocalLightSleepSonarOverlay _localSonarOverlay = default!;
    private RemoteLightSleepSonarOverlay _remoteSonarOverlay = default!;

    public override void Initialize()
    {
        base.Initialize();
        _remoteControl = EntityManager.System<RemoteControlInterface>();
        _remoteControl.RemoteViewportEntityChanged += OnRemoteViewportEntityChanged;
        _localSonarOverlay = new LocalLightSleepSonarOverlay();
        _remoteSonarOverlay = new RemoteLightSleepSonarOverlay();
    }

    public override void Shutdown()
    {
        _remoteControl.RemoteViewportEntityChanged -= OnRemoteViewportEntityChanged;
        RemoveSonarOverlays();
        base.Shutdown();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_timing.IsFirstTimePredicted)
            return;

        RefreshOverlays();
    }

    private void OnRemoteViewportEntityChanged(EntityUid? entity)
        => RefreshOverlays();

    private void RefreshOverlays()
    {
        var localViewer = _player.LocalEntity;
        var remoteViewer = _remoteControl.RemoteViewportEntity;
        if (remoteViewer == localViewer)
            remoteViewer = null;

        UpdateViewerOverlay(_localSonarOverlay, localViewer);
        UpdateViewerOverlay(_remoteSonarOverlay, remoteViewer);
    }

    private void UpdateViewerOverlay<TOverlay>(TOverlay overlay, EntityUid? viewer)
        where TOverlay : LightSleepSonarOverlay
    {
        EntityUid? activeViewer = viewer is { } entity && _lightSleep.IsLightSleepActive(entity)
            ? entity
            : null;
        overlay.SetViewer(activeViewer);

        if (activeViewer != null)
        {
            if (!_overlayManager.HasOverlay<TOverlay>())
                _overlayManager.AddOverlay(overlay);
        }
        else if (_overlayManager.HasOverlay<TOverlay>())
        {
            _overlayManager.RemoveOverlay(overlay);
        }
    }

    private void RemoveSonarOverlays()
    {
        _localSonarOverlay.SetViewer(null);
        _remoteSonarOverlay.SetViewer(null);

        if (_overlayManager.HasOverlay<LocalLightSleepSonarOverlay>())
            _overlayManager.RemoveOverlay(_localSonarOverlay);

        if (_overlayManager.HasOverlay<RemoteLightSleepSonarOverlay>())
            _overlayManager.RemoveOverlay(_remoteSonarOverlay);
    }
}
