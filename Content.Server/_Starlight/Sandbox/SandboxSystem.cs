using System.Linq;
using System.Numerics;
using Robust.Server.GameObjects;
using Robust.Server.Physics;
using Robust.Server.Placement;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Placement;
using Robust.Shared.Player;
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
    private readonly List<(Entity<MapGridComponent> Target, Entity<MapGridComponent> Other)> _pendingMerges = [];
    private readonly HashSet<(EntityUid Grid, Vector2i Tile)> _redirectedTiles = [];

    private bool CanPlace(ICommonSession session)
        => IsSandboxEnabled || _conGroupController.CanAdminPlace(session);

    [SubscribeLocalEvent]
    private void OnPlacementRequestAttempt(ref PlacementRequestAttemptEvent ev)
    {
        if (!CanPlace(ev.Session))
            ev.Cancelled = true;
    }

    [SubscribeNetworkEvent(before: new[] { typeof(PlacementSystem) })]
    private void OnRequestPlaceTiles(RequestPlaceTilesEvent msg, EntitySessionEventArgs args)
    {
        _pendingMerges.Clear();
        _redirectedTiles.Clear();

        if (msg.TileType == 0 || !CanPlace(args.SenderSession))
            return;

        PruneExpiredGrids(_timing.CurTime);

        // A redirected tile can make the next coordinate of a line or grid placement adjacent too,
        // so repeat until nothing changes. Redirected coordinates are on a grid and are skipped afterwards.
        bool changed;
        do
        {
            changed = false;
            for (var i = 0; i < msg.Coordinates.Count; i++)
            {
                if (!TryRedirectToAdjacentGrid(msg.Coordinates[i], out var redirected))
                    continue;

                msg.Coordinates[i] = redirected;
                changed = true;
            }
        } while (changed);
    }

    [SubscribeLocalEvent]
    private void OnPlacementTile(PlacementTileEvent ev)
    {
        var now = _timing.CurTime;
        PruneExpiredGrids(now);

        if (ev.Tile.IsEmpty)
        {
            _pendingMerges.Clear();
            return;
        }

        foreach (var change in ev.Grids)
        {
            if (change.CreatedGrid || _placedGrids.ContainsKey(change.Grid))
                _placedGrids[change.Grid] = now;
        }

        foreach (var (target, other) in _pendingMerges)
            TryMerge(target, other);

        _pendingMerges.Clear();
    }

    private void PruneExpiredGrids(TimeSpan now)
    {
        _expired.Clear();
        foreach (var (uid, time) in _placedGrids)
            if (now - time > _mergeWindow || TerminatingOrDeleted(uid))
                _expired.Add(uid);
        foreach (var uid in _expired)
            _placedGrids.Remove(uid);
    }

    private bool TryRedirectToAdjacentGrid(NetCoordinates netCoords, out NetCoordinates redirected)
    {
        redirected = netCoords;

        var coords = GetCoordinates(netCoords);
        if (!coords.IsValid(EntityManager) || HasComp<MapGridComponent>(coords.EntityId))
            return false;

        var mapCoords = _transform.ToMapCoordinates(coords);
        if (mapCoords.MapId == MapId.Nullspace || _map.TryFindGridAt(mapCoords, out _, out _))
            return false;

        _grids.Clear();
        _map.FindGridsIntersecting(mapCoords.MapId, Box2.CenteredAround(mapCoords.Position, new Vector2(2f)),
            ref _grids, includeMap: false);
        _adjacent.Clear();
        foreach (var grid in _grids.Where(grid =>
                    HasAdjacentTile(grid, _map.WorldToTile(grid, grid.Comp, mapCoords.Position))))
            _adjacent.Add(grid);

        if (_adjacent.Count == 0)
            return false;

        var target = _adjacent[0];
        foreach (var grid in _adjacent.Where(grid => IsBetterTarget(grid, target)))
            target = grid;

        foreach (var grid in _adjacent.Where(grid => grid.Owner != target.Owner && _placedGrids.ContainsKey(grid)))
        {
            if (!_pendingMerges.Contains((target, grid)))
                _pendingMerges.Add((target, grid));
        }

        var tile = _map.WorldToTile(target, target.Comp, mapCoords.Position);
        _redirectedTiles.Add((target.Owner, tile));
        redirected = GetNetCoordinates(_map.GridTileToLocal(target, target.Comp, tile));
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
        {
            if (_redirectedTiles.Contains((grid.Owner, tile + offset)))
                return true;

            if (_map.TryGetTileRef(grid, grid.Comp, tile + offset, out var tileRef) && !tileRef.Tile.IsEmpty)
                return true;
        }

        return false;
    }
}
