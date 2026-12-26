using Content.Server.Atmos.Components;
using Content.Shared._Starlight.Explosion;
using Content.Shared._Starlight.Explosion.Components;
using Content.Shared.Explosion.Components;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;

namespace Content.Server._Starlight.Explosion;

public sealed partial class ExplosionAftermathSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SootSystem _soot = default!;

    private static readonly EntProtoId SmokePrototype = "ExplosionSmoke";

    private const float FullIntensity = 8f;
    private const int MaxSmokeTiles = 160;
    private const int MaxSootTiles = 40000;

    private readonly List<(Vector2i Tile, float Strength)> _smokeCandidates = new();
    private readonly Dictionary<EntityUid, List<EntityUid>> _smokeByExplosion = new();

    public void OnExplosionSpawned(
        EntityUid explosionVisual,
        Entity<MapGridComponent> grid,
        Dictionary<int, List<Vector2i>> tileLists,
        List<float> intensity,
        float smokeAmountMultiplier,
        bool smokeUntilExplosionFinished)
    {
        AddSoot(grid, tileLists, intensity);
        SpawnSmoke(explosionVisual, grid, tileLists, intensity, smokeAmountMultiplier, smokeUntilExplosionFinished);
    }

    public void OnExplosionFinished(EntityUid explosionVisual)
    {
        if (!_smokeByExplosion.Remove(explosionVisual, out var smokeEntities))
            return;

        foreach (var smoke in smokeEntities)
        {
            if (Exists(smoke) && !EntityManager.IsQueuedForDeletion(smoke))
                QueueDel(smoke);
        }
    }

    [SubscribeLocalEvent]
    private void OnExplosionVisualShutdown(Entity<ExplosionVisualsComponent> ent, ref ComponentShutdown args)
        => OnExplosionFinished(ent.Owner);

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

            var strength = Math.Clamp(0.2f + (intensity[iteration] / FullIntensity), 0f, 1f);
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

    private void SpawnSmoke(
        EntityUid explosionVisual,
        Entity<MapGridComponent> grid,
        Dictionary<int, List<Vector2i>> tileLists,
        List<float> intensity,
        float smokeAmountMultiplier,
        bool smokeUntilExplosionFinished)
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

        var chance = Math.Clamp(
            MaxSmokeTiles * smokeAmountMultiplier / _smokeCandidates.Count,
            0f,
            0.85f);
        foreach (var (tile, strength) in _smokeCandidates)
        {
            if (!_random.Prob(chance * (0.5f + (0.5f * strength))))
                continue;

            var coords = _map.GridTileToLocal(grid, grid.Comp, tile);
            var smoke = SpawnAttachedTo(SmokePrototype, coords);

            if (smokeUntilExplosionFinished)
            {
                if (!_smokeByExplosion.TryGetValue(explosionVisual, out var smokeEntities))
                    _smokeByExplosion.Add(explosionVisual, smokeEntities = new List<EntityUid>());

                smokeEntities.Add(smoke);
            }

            var cloud = EnsureComp<SmokeCloudComponent>(smoke);
            cloud.Density = Math.Clamp(strength * _random.NextFloat(0.75f, 1.1f), 0.35f, 1f);
            Dirty(smoke, cloud);

            var despawn = EnsureComp<TimedDespawnComponent>(smoke);
            despawn.Lifetime = _random.NextFloat(8f, 14f) * (0.6f + (0.4f * strength));
        }
    }

    private bool IsWallTile(EntityUid gridUid, Vector2i tile)
    {
        if (!TryComp<MapGridComponent>(gridUid, out var grid))
            return false;

        var anchored = _map.GetAnchoredEntities(gridUid, grid, tile);
        while (anchored.MoveNext(out var ent))
        {
            if (TryComp<AirtightComponent>(ent, out var airtight) && airtight.AirBlocked)
                return true;
        }

        return false;
    }
}
