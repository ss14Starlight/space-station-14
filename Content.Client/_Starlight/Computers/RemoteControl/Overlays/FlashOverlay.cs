using System.Linq;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared.Flash.Components;
using Content.Shared.StatusEffect;
using Robust.Client.Graphics;

// ReSharper disable CheckNamespace
namespace Content.Client.Flash;

public sealed partial class FlashOverlay
{
    private RemoteControlInterface _remoteControl = default!;
    private readonly Dictionary<EntityUid, Texture> _screenshots = [];

    private void InitializeStarlight()
        => _remoteControl = _entityManager.System<RemoteControlInterface>();

    public void EnsureScreenCaptureForViewer(EntityUid viewer)
    {
        if (!_screenshots.ContainsKey(viewer))
            RequestScreenTexture = true;
    }

    public void RemoveViewer(EntityUid viewer)
    {
        _screenshots.Remove(viewer);
        UpdateScreenTextureRequest();
    }

    public void Reset()
    {
        _screenshots.Clear();
        RequestScreenTexture = false;
    }

    private bool TryGetPercentComplete(EntityUid viewer, out float percentComplete)
    {
        percentComplete = 1f;
        if (!_entityManager.HasComponent<FlashedComponent>(viewer)
            || !_entityManager.TryGetComponent<StatusEffectsComponent>(viewer, out var status)
            || !_statusSys.TryGetTime(viewer, _flash.FlashedKey, out var time, status))
            return false;

        var lastsFor = (float)(time.Value.Item2 - time.Value.Item1).TotalSeconds;
        var timeDone = (float)(_timing.CurTime - time.Value.Item1).TotalSeconds;
        percentComplete = timeDone / lastsFor;
        return true;
    }

    private void UpdateScreenTextureRequest()
    {
        if (_remoteControl.GetViewportEntities().Any(viewer => _entityManager.HasComponent<FlashedComponent>(viewer) && !_screenshots.ContainsKey(viewer)))
        {
            RequestScreenTexture = true;
            return;
        }

        RequestScreenTexture = false;
    }
}
