using Content.Server.Atmos.Components;
using Content.Shared._Starlight.Explosion;
using Content.Shared._Starlight.Explosion.Components;
using Content.Shared.Maps;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;

namespace Content.Server._Starlight.Explosion;

public sealed partial class ExplosionAftermathSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private ITileDefinitionManager _tileDefs = default!;
    [Dependency] private SootSystem _soot = default!;

    private static readonly EntProtoId SmokePrototype = "ExplosionSmoke";

    private const float FullIntensity = 8f;
    private const int MaxSmokeTiles = 160;
    private const int MaxSootTiles = 40000;

    private readonly List<(Vector2i Tile, float Strength)> _smokeCandidates = new();

    public void OnExplosionSpawned(Entity<MapGridComponent> grid, Dictionary<int, List<Vector2i>> tileLists, List<float> intensity)
    {
        AddSoot(grid, tileLists, intensity);
        SpawnSmoke(grid, tileLists, intensity);
    }

    public bool CleanTile(EntityUid gridUid, Vector2i tile, byte amount = 255)
        => _soot.CleanTile(gridUid, tile, amount);

    private void AddSoot(Entity<MapGridComponent> grid, Dictionary<int, List<Vector2i>> tileLists, List<float> intensity)
    {
        var soot = EnsureComp<SootGridComponent>(grid);
        var changed = false;

        foreach (var (iteration, tiles) in tileLists)
        {
            if (iteration >= intensity.Count)
                continue;

            var strength = Math.Clamp(0.2f + intensity[iteration] / FullIntensity, 0f, 1f);
            foreach (var tile in tiles)
            {
                var add = (byte) Math.Clamp(strength * _random.NextFloat(150f, 255f), 1f, 255f);
                if (soot.Tiles.TryGetValue(tile, out var current))
                {
                    soot.Tiles[tile] = (byte) Math.Min(255, current + add);
                    changed = true;
                    continue;
                }

                if (soot.Tiles.Count >= MaxSootTiles)
                    continue;

                if (!_map.TryGetTileRef(grid, grid.Comp, tile, out var tileRef) || tileRef.Tile.IsEmpty)
                    continue;

                soot.Tiles[tile] = add;
                changed = true;
            }
        }

        if (changed)
            Dirty(grid, soot);
    }

    private void SpawnSmoke(Entity<MapGridComponent> grid, Dictionary<int, List<Vector2i>> tileLists, List<float> intensity)
    {
        _smokeCandidates.Clear();
        foreach (var (iteration, tiles) in tileLists)
        {
            if (iteration >= intensity.Count)
                continue;

            var strength = Math.Clamp(intensity[iteration] / FullIntensity, 0.25f, 1f);
            foreach (var tile in tiles)
            {
                if (!_map.TryGetTileRef(grid, grid.Comp, tile, out var tileRef) || tileRef.Tile.IsEmpty)
                    continue;

                if (IsWallTile(grid, tile))
                    continue;

                _smokeCandidates.Add((tile, strength));
            }
        }

        if (_smokeCandidates.Count == 0)
            return;

        var chance = Math.Min(0.85f, MaxSmokeTiles / (float) _smokeCandidates.Count);
        foreach (var (tile, strength) in _smokeCandidates)
        {
            if (!_random.Prob(chance * (0.5f + 0.5f * strength)))
                continue;

            var coords = _map.GridTileToLocal(grid, grid.Comp, tile);
            var smoke = Spawn(SmokePrototype, coords);

            var cloud = EnsureComp<SmokeCloudComponent>(smoke);
            cloud.Density = Math.Clamp(strength * _random.NextFloat(0.75f, 1.1f), 0.35f, 1f);
            Dirty(smoke, cloud);

            var despawn = EnsureComp<TimedDespawnComponent>(smoke);
            despawn.Lifetime = _random.NextFloat(8f, 14f) * (0.6f + 0.4f * strength);
        }
    }

    private bool IsSubFloor(Tile tile)
        => _tileDefs[tile.TypeId] is ContentTileDefinition { IsSubFloor: true };

    private bool IsWallTile(EntityUid gridUid, Vector2i tile)
    {
        if (!TryComp<MapGridComponent>(gridUid, out var grid))
            return false;

        var anchored = _map.GetAnchoredEntitiesEnumerator(gridUid, grid, tile);
        while (anchored.MoveNext(out var ent))
        {
            if (TryComp<AirtightComponent>(ent, out var airtight) && airtight.AirBlocked)
                return true;
        }

        return false;
    }

    [SubscribeLocalEvent]
    private void OnTileChanged(Entity<SootGridComponent> ent, ref TileChangedEvent args)
    {
        var changed = false;
        foreach (var change in args.Changes)
        {
            if (change.NewTile.IsEmpty || IsSubFloor(change.OldTile) && !IsSubFloor(change.NewTile))
                changed |= ent.Comp.Tiles.Remove(change.GridIndices);
        }

        if (changed)
            Dirty(ent);
    }
}
