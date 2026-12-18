using System.Linq;
using System.Numerics;
using Robust.Server.GameObjects;
using Robust.Server.Physics;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Placement;
using Robust.Shared.Timing;

// ReSharper disable CheckNamespace
namespace Content.Server.Sandbox;

public sealed partial class SandboxSystem
{
    [Dependency] private MapSystem _map = null!;
    [Dependency] private TransformSystem _transform = null!;
    [Dependency] private GridFixtureSystem _gridFixture = null!;
    [Dependency] private IGameTiming _timing = null!;

    private static readonly TimeSpan _mergeWindow = TimeSpan.FromSeconds(0.5);

    private static readonly Vector2i[] _cardinalOffsets =
    [
        Vector2i.Right,
        Vector2i.Left,
        Vector2i.Up,
        Vector2i.Down
    ];

    private readonly Dictionary<EntityUid, TimeSpan> _placedGrids = [];
    private List<Entity<MapGridComponent>> _grids = [];
    private readonly List<Entity<MapGridComponent>> _adjacent = [];
    private readonly List<EntityUid> _expired = [];

    [SubscribeLocalEvent]
    private void OnPlacementRequestAttempt(ref PlacementRequestAttemptEvent ev)
    {
        if (!IsSandboxEnabled && !_conGroupController.CanAdminPlace(ev.Session))
            ev.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnPlacementTile(PlacementTileEvent ev)
    {
        var now = _timing.CurTime;

        _expired.Clear();
        foreach (var (uid, time) in _placedGrids)
            if (now - time > _mergeWindow || TerminatingOrDeleted(uid))
                _expired.Add(uid);
        foreach (var uid in _expired)
            _placedGrids.Remove(uid);
        if (ev.Tile.IsEmpty)
            return;

        foreach (var change in ev.Grids)
        {
            if (!change.CreatedGrid)
            {
                if (_placedGrids.ContainsKey(change.Grid))
                    _placedGrids[change.Grid] = now;
                continue;
            }

            if (!TryMoveToAdjacentGrid(change, ev.Tile, now))
                _placedGrids[change.Grid] = now;
        }
    }

    private bool TryMoveToAdjacentGrid(PlacementGridTiles change, Tile tile, TimeSpan now)
    {
        if (!TryComp<MapGridComponent>(change.Grid, out var newGrid) || change.Indices.Count == 0)
            return false;

        var mapId = Transform(change.Grid).MapID;
        var positions = new List<Vector2>(change.Indices.Count);
        foreach (var index in change.Indices)
            positions.Add(_map.GridTileToWorldPos(change.Grid, newGrid, index));

        var bounds = new Box2(positions[0], positions[0]);
        foreach (var position in positions)
            bounds = bounds.ExtendToContain(position);

        _grids.Clear();
        _map.FindGridsIntersecting(mapId, bounds.Enlarged(1f), ref _grids, includeMap: false);
        _adjacent.Clear();
        foreach (var grid in _grids)
        {
            if (grid.Owner == change.Grid)
                continue;

            foreach (var position in positions)
            {
                if (!HasAdjacentTile(grid, _map.WorldToTile(grid, grid.Comp, position)))
                    continue;

                _adjacent.Add(grid);
                break;
            }
        }

        if (_adjacent.Count == 0)
            return false;

        var target = _adjacent[0];
        foreach (var grid in _adjacent.Where(grid => IsBetterTarget(grid, target)))
            target = grid;

        var tiles = new List<(Vector2i, Tile)>(positions.Count);
        foreach (var position in positions)
            tiles.Add((_map.WorldToTile(target, target.Comp, position), tile));

        _map.SetTiles(target, target.Comp, tiles);
        Del(change.Grid);

        if (_placedGrids.ContainsKey(target))
            _placedGrids[target] = now;

        foreach (var grid in _adjacent.Where(grid => grid.Owner != target.Owner && _placedGrids.ContainsKey(grid)))
            TryMerge(target, grid);

        return true;
    }

    private bool IsBetterTarget(Entity<MapGridComponent> grid, Entity<MapGridComponent> current)
    {
        var gridPlaced = _placedGrids.ContainsKey(grid);
        var currentPlaced = _placedGrids.ContainsKey(current);

        if (gridPlaced != currentPlaced)
            return !gridPlaced;

        return Box2.Area(grid.Comp.LocalAABB) > Box2.Area(current.Comp.LocalAABB);
    }

    private void TryMerge(Entity<MapGridComponent> target, Entity<MapGridComponent> other)
    {
        if (TerminatingOrDeleted(target) || TerminatingOrDeleted(other))
            return;

        var targetXform = Transform(target);
        var otherXform = Transform(other);

        if (!_transform.GetWorldRotation(targetXform).EqualsApprox(_transform.GetWorldRotation(otherXform)))
            return;

        var offset = Vector2.Transform(_transform.GetWorldPosition(otherXform),
            _transform.GetInvWorldMatrix(targetXform));
        var rounded = new Vector2i((int)MathF.Round(offset.X), (int)MathF.Round(offset.Y));

        if ((offset - rounded).Length() > 0.01f)
            return;

        _gridFixture.Merge(target, other, rounded, Angle.Zero, target.Comp, other.Comp, targetXform, otherXform);
        _placedGrids.Remove(other);
    }

    private bool HasAdjacentTile(Entity<MapGridComponent> grid, Vector2i tile)
    {
        foreach (var offset in _cardinalOffsets)
            if (_map.TryGetTileRef(grid, grid.Comp, tile + offset, out var tileRef) && !tileRef.Tile.IsEmpty)
                return true;

        return false;
    }
}
