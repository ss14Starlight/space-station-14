using System.Linq;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared.GameTicking;
using Content.Shared.Inventory.Events;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;

// ReSharper disable CheckNamespace
namespace Content.Client.Overlays;

public abstract partial class EquipmentHudSystem<T> where T : IComponent
{
    private RemoteControlInterface _remoteControl = default!;

    public bool TryGetComponentsForViewer(EntityUid? viewer, out List<T> components)
    {
        var entity = viewer ?? _player.LocalSession?.AttachedEntity;
        if (entity is not { } viewerEntity)
        {
            components = [];
            return false;
        }

        var ev = new RefreshEquipmentHudEvent<T>(TargetSlots);
        RaiseLocalEvent(viewerEntity, ref ev);
        components = ev.Components;
        return ev.Active;
    }

    public bool IsActiveForViewer(EntityUid? viewer)
        => TryGetComponentsForViewer(viewer, out _);

    private void InitializeStarlight()
    {
        _remoteControl = EntityManager.System<RemoteControlInterface>();
        _remoteControl.RemoteViewportEntityChanged += OnRemoteViewportEntityChanged;
    }

    public override void Shutdown()
    {
        _remoteControl.RemoteViewportEntityChanged -= OnRemoteViewportEntityChanged;
        base.Shutdown();
    }

    private void OnRemoteViewportEntityChanged(EntityUid? entity)
        => RefreshOverlay();

    protected virtual void OnViewersUpdated()
    {
    }

    protected bool HasHudForAnyViewport()
        => _remoteControl.GetViewportEntities().Any(viewer => IsActiveForViewer(viewer));

    protected void RefreshOverlayForAnyViewport(IOverlayManager overlayManager, Overlay overlay)
    {
        if (HasHudForAnyViewport())
            overlayManager.AddOverlay(overlay);
        else
            overlayManager.RemoveOverlay(overlay);
    }
}
