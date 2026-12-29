// ReSharper disable once CheckNamespace
namespace Content.Shared.Changeling.Systems;

public abstract partial class SharedChangelingIdentitySystem
{
    private void QueueDeleteIdentityMap()
    {
        if (PausedMapId is not { } mapId)
            return;

        // A new identity may be granted before the queued deletion is processed.
        PausedMapId = null;
        if (_map.MapExists(mapId))
            _map.QueueDeleteMap(mapId);
    }
}
