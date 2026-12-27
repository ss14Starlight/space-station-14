using Content.Server.IgnitionSource;
using Content.Shared._ES.Sparks;
using Content.Shared._Starfall.Particles.Visuals;
using Content.Shared._Starlight;
using Content.Shared.Administration.Logs;
using Robust.Shared.Containers;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

// ReSharper disable once CheckNamespace
namespace Content.Server._Starfall.Particles.Visuals;

public sealed partial class SparksOnDamageSystem
{
    [Dependency] private ESSparksSystem _sparks = null!;
    [Dependency] private ISharedAdminLogManager _adminLog = null!;
    [Dependency] private SharedContainerSystem _containers = null!;
    [Dependency] private SharedMapSystem _map = null!;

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

    [SubscribeLocalEvent]
    private void OnGridSplit(ref GridSplitEvent args)
    {
        if (_ignitionWindows.Count == 0 || !TryComp(args.Grid, out MapGridComponent? oldGrid))
            return;

        for (var i = 0; i < _ignitionWindows.Count; i++)
        {
            var window = _ignitionWindows[i];
            if (window.Grid != args.Grid || (_map.TryGetTile(oldGrid, window.Tile, out var oldTile) && !oldTile.IsEmpty))
                continue;

            var position = _map.GridTileToWorldPos(args.Grid, oldGrid, window.Tile);
            foreach (var newGrid in args.NewGrids)
            {
                if (!TryComp(newGrid, out MapGridComponent? grid)
                    || !_map.TryGetTileRef(newGrid, grid, position, out var tile)
                    || tile.Tile.IsEmpty)
                    continue;

                _ignitionWindows[i] = window with { Grid = newGrid, Tile = tile.GridIndices };
                break;
            }
        }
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
