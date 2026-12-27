using Content.Shared.StatusIcon;
using Content.Shared.Overlays;

// ReSharper disable CheckNamespace
namespace Content.Client.Overlays;

public sealed partial class ShowHealthIconsSystem
{
    private readonly Dictionary<EntityUid, DamageContainerCache> _viewerDamageContainerCache = new();
    private DamageContainerCache? _localDamageContainerCache;

    public void BeginStatusIconDraw()
    {
        _viewerDamageContainerCache.Clear();
        _localDamageContainerCache = null;
    }

    private bool TryGetDamageContainersForViewer(EntityUid? viewer, out HashSet<string> damageContainers)
    {
        DamageContainerCache cache;
        if (viewer is { } viewerEntity)
        {
            if (!_viewerDamageContainerCache.TryGetValue(viewerEntity, out cache))
            {
                cache = CollectDamageContainersForViewer(viewerEntity);
                _viewerDamageContainerCache.Add(viewerEntity, cache);
            }
        }
        else if (_localDamageContainerCache is { } localCache)
        {
            cache = localCache;
        }
        else
        {
            cache = CollectDamageContainersForViewer(null);
            _localDamageContainerCache = cache;
        }

        damageContainers = cache.DamageContainers;
        return cache.IsActive;
    }

    private DamageContainerCache CollectDamageContainersForViewer(EntityUid? viewer)
    {
        if (!TryGetComponentsForViewer(viewer, out var hudComponents))
            return new DamageContainerCache(false, new());

        var damageContainers = new HashSet<string>();
        foreach (var hud in hudComponents)
        {
            foreach (var damageContainer in hud.DamageContainers)
                damageContainers.Add(damageContainer);
        }

        return new DamageContainerCache(true, damageContainers);
    }

    private readonly record struct DamageContainerCache(bool IsActive, HashSet<string> DamageContainers);
}
