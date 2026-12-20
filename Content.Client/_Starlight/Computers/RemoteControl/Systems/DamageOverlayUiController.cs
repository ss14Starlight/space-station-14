using System.Linq;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Client.UserInterface.Controllers;

// ReSharper disable CheckNamespace
namespace Content.Client.UserInterface.Systems.DamageOverlays;

public sealed partial class DamageOverlayUiController :
    IOnSystemLoaded<RemoteControlInterface>,
    IOnSystemUnloaded<RemoteControlInterface>
{
    private RemoteControlInterface? _remoteControl;
    private EntityUid? _lastRemoteEntity;

    public void OnSystemLoaded(RemoteControlInterface system)
    {
        _remoteControl = system;
        _overlay.SetRemoteControl(system);
        system.RemoteViewportEntityChanged += OnRemoteViewportEntityChanged;
        _lastRemoteEntity = system.RemoteViewportEntity;
    }

    public void OnSystemUnloaded(RemoteControlInterface system)
    {
        if (_remoteControl != system)
            return;

        system.RemoteViewportEntityChanged -= OnRemoteViewportEntityChanged;
        _remoteControl = null;
        _overlay.SetRemoteControl(null);
        _overlayManager.RemoveOverlay(_overlay);
        _lastRemoteEntity = null;
    }

    private void OnRemoteViewportEntityChanged(EntityUid? entity)
    {
        if (_lastRemoteEntity is { } previous && previous != entity)
            _overlay.ClearViewer(previous);

        _lastRemoteEntity = entity;
        if (entity is { } viewer)
            RefreshViewer(viewer);

        UpdateOverlayRegistration();
    }

    private void RefreshViewer(EntityUid viewer)
    {
        _overlay.ClearViewerState(viewer);
        if (EntityManager.TryGetComponent<MobStateComponent>(viewer, out var mobState)
            && mobState.CurrentState != MobState.Dead)
            UpdateOverlays(viewer, mobState);
    }

    private bool IsViewportEntity(EntityUid entity)
        => _remoteControl is { } remoteControl
            && remoteControl.GetViewportEntities().Any(viewer => viewer == entity);

    private void UpdateOverlayRegistration()
    {
        if (_remoteControl is { } remoteControl
            && remoteControl.GetViewportEntities().Any(viewer => EntityManager.HasComponent<MobStateComponent>(viewer)))
        {
            _overlayManager.AddOverlay(_overlay);
            return;
        }

        _overlayManager.RemoveOverlay(_overlay);
    }
}
