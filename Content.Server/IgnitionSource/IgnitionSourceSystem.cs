using Content.Server.Atmos.EntitySystems;
using Content.Shared.IgnitionSource;
using Robust.Shared.Containers;

namespace Content.Server.IgnitionSource;

public sealed partial class IgnitionSourceSystem : SharedIgnitionSourceSystem
{
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedContainerSystem _container = default!; // STARLIGHT

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        #region Starlight
        // pretty much redid all of this
        _updateAccumulator += frameTime;
        if (_updateAccumulator < UpdateInterval)
            return;

        _updateAccumulator -= UpdateInterval;

        if (_activeSources.Count == 0 && !_damageSparks.HasActiveIgnitionSources)
            return;

        // Snapshot because exposing a tile can ignite or extinguish entities and mutate the active set.
        _sourceSnapshot.Clear();
        _sourceSnapshot.AddRange(_activeSources);
        _tileExposures.Clear();

        foreach (var uid in _sourceSnapshot)
        {
            if (!_ignitionQuery.TryComp(uid, out var comp) || !comp.Ignited)
            {
                _activeSources.Remove(uid);
                continue;
            }

            if(_container.IsEntityOrParentInContainer(uid))
                continue;

            if (!TryComp(uid, out TransformComponent? xform) || xform.GridUid is not { } gridUid) // Starlight
                continue;

            var position = _transform.GetGridOrMapTilePosition(uid, xform);
            AddIgnitionExposure(gridUid, position, comp.Temperature, 50f, uid);
        }

        _damageSparks.CollectIgnitionExposures(this);

        foreach (var (key, exposure) in _tileExposures)
        {
            _atmosphere.HotspotExpose(key.Grid, key.Tile, exposure.Temperature, exposure.Volume, exposure.Source, true);
        }
        #endregion
    }
}
