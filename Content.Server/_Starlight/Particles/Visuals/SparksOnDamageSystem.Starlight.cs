using Content.Server.IgnitionSource;
using Content.Shared._ES.Sparks;
using Content.Shared._Starfall.Particles.Visuals;
using Content.Shared.Administration.Logs;
using Robust.Shared.Containers;

// ReSharper disable once CheckNamespace
namespace Content.Server._Starfall.Particles.Visuals;

public sealed partial class SparksOnDamageSystem
{
    [Dependency] private ESSparksSystem _sparks = null!;
    [Dependency] private ISharedAdminLogManager _adminLog = null!;
    [Dependency] private SharedContainerSystem _containers = null!;

    internal bool HasActiveIgnitionSources => _activeIgnitionSources.Count > 0;

    internal void CollectIgnitionExposures(IgnitionSourceSystem ignition)
    {
        _expiredIgnitionSources.Clear();
        var now = _timing.CurTime;
        foreach (var (uid, window) in _activeIgnitionSources)
        {
            if ((!window.Pending && now >= window.Ends)
                || !_power.IsPowered(uid)
                || !TryComp(uid, out SparksOnDamageComponent? sparks)
                || !TryComp(uid, out TransformComponent? transform))
            {
                _expiredIgnitionSources.Add(uid);
                continue;
            }

            if (transform.GridUid is { } grid && !_containers.IsEntityOrParentInContainer(uid))
            {
                var tile = _transform.GetGridOrMapTilePosition(uid, transform);
                ignition.AddIgnitionExposure(grid, tile, sparks.IgnitionTemperature, sparks.IgnitionVolume, uid);
            }

            // Give short and zero-duration bursts their first exposure on the shared ignition tick.
            if (now >= window.Ends)
                _expiredIgnitionSources.Add(uid);
            else if (window.Pending)
                _activeIgnitionSources[uid] = (window.Ends, false);
        }

        foreach (var uid in _expiredIgnitionSources)
            _activeIgnitionSources.Remove(uid);
    }
}
