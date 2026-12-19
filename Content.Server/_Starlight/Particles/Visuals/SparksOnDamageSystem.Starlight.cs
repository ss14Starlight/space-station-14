using Content.Server.IgnitionSource;
using Content.Shared._ES.Sparks;
using Content.Shared._Starfall.Particles.Visuals;
using Content.Shared._Starlight;
using Content.Shared.Administration.Logs;
using Robust.Shared.Containers;
using Robust.Shared.Maths;

// ReSharper disable once CheckNamespace
namespace Content.Server._Starfall.Particles.Visuals;

public sealed partial class SparksOnDamageSystem
{
    [Dependency] private ESSparksSystem _sparks = null!;
    [Dependency] private ISharedAdminLogManager _adminLog = null!;
    [Dependency] private SharedContainerSystem _containers = null!;

    private readonly List<SparkIgnitionWindow> _ignitionWindows = [];

    internal bool HasActiveIgnitionSources => _ignitionWindows.Count > 0;

    private void QueueIgnition(Entity<TransformComponent> source, SparksOnDamageComponent sparks)
    {
        if (source.Comp.GridUid is not { } grid || _containers.IsEntityOrParentInContainer(source.Owner))
            return;

        var tile = _transform.GetGridOrMapTilePosition(source.Owner, source.Comp);

        _ignitionWindows.Add(new SparkIgnitionWindow(grid, tile, source.Owner, sparks.IgnitionTemperature,
            sparks.IgnitionVolume, _timing.CurTime + sparks.IgnitionDuration, Pending: true));
    }

    internal void CollectIgnitionExposures(IgnitionSourceSystem ignition)
    {
        var now = _timing.CurTime;
        for (var i = _ignitionWindows.Count - 1; i >= 0; i--)
        {
            var window = _ignitionWindows[i];
            if (Deleted(window.Grid))
            {
                _ignitionWindows.RemoveSwapBack(i);
                continue;
            }

            // Give short and zero-duration bursts their first exposure on the shared ignition tick.
            if (window.Pending || now < window.Ends)
                ignition.AddIgnitionExposure(window.Grid, window.Tile, window.Temperature, window.Volume, window.Source);

            if (now >= window.Ends)
                _ignitionWindows.RemoveSwapBack(i);
            else if (window.Pending)
                _ignitionWindows[i] = window with { Pending = false };
        }
    }

    private readonly record struct SparkIgnitionWindow(
        EntityUid Grid,
        Vector2i Tile,
        EntityUid Source,
        float Temperature,
        float Volume,
        TimeSpan Ends,
        bool Pending);
}
