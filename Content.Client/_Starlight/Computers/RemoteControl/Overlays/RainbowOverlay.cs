using Content.Client._Starlight.Computers.RemoteControl;

// ReSharper disable CheckNamespace
namespace Content.Client.Drugs;

public sealed partial class RainbowOverlay
{
    private RemoteControlInterface _remoteControl = default!;
    private readonly Dictionary<EntityUid, RainbowViewerState> _viewerStates = [];

    private void InitializeStarlight()
        => _remoteControl = _entityManager.System<RemoteControlInterface>();

    public void ResetViewer(EntityUid viewer, float phase)
        => _viewerStates[viewer] = new RainbowViewerState { Phase = phase };

    public void RemoveViewer(EntityUid viewer)
        => _viewerStates.Remove(viewer);

    private struct RainbowViewerState
    {
        public float Intoxication;
        public float TimeTicker;
        public float Phase;
    }
}
