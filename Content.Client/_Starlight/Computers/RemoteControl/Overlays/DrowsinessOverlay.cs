using Content.Client._Starlight.Computers.RemoteControl;

// ReSharper disable CheckNamespace
namespace Content.Client.Drowsiness;

public sealed partial class DrowsinessOverlay
{
    private RemoteControlInterface _remoteControl = default!;
    private readonly Dictionary<EntityUid, float> _currentPower = [];

    private void InitializeStarlight()
        => _remoteControl = _entityManager.System<RemoteControlInterface>();

    public void RemoveViewer(EntityUid viewer)
        => _currentPower.Remove(viewer);

    private float GetVisualScale(EntityUid viewer)
        => Math.Clamp(_currentPower.GetValueOrDefault(viewer) / PowerDivisor, 0.0f, 1.0f);
}
