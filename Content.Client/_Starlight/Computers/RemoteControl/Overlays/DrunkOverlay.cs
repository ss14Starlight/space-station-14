using Content.Client._Starlight.Computers.RemoteControl;
using Robust.Client.Graphics;

// ReSharper disable CheckNamespace
namespace Content.Client.Drunk;

public sealed partial class DrunkOverlay
{
    private RemoteControlInterface _remoteControl = default!;
    private readonly Dictionary<EntityUid, float> _boozePower = [];
    private readonly Dictionary<EntityUid, float> _phases = [];
    private readonly Dictionary<EntityUid, ScreenCaptureCache> _cachedScreenTextures = [];

    private void InitializeStarlight()
        => _remoteControl = _entityManager.System<RemoteControlInterface>();

    public void ResetViewer(EntityUid viewer, float phase)
    {
        _boozePower[viewer] = 0f;
        _phases[viewer] = phase;
        _cachedScreenTextures.Remove(viewer);
    }

    public bool HasViewer(EntityUid viewer)
        => _boozePower.ContainsKey(viewer) && _phases.ContainsKey(viewer);

    public void RemoveViewer(EntityUid viewer)
    {
        _boozePower.Remove(viewer);
        _phases.Remove(viewer);
        _cachedScreenTextures.Remove(viewer);
    }

    private readonly record struct ScreenCaptureCache(Texture? Texture, TimeSpan NextScreenCapture);
}
