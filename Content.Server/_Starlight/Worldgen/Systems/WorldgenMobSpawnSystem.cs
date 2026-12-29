using System.Numerics;
using Content.Server.Worldgen.Components;
using Content.Server.Worldgen.Components.Debris;
using Content.Server.Worldgen.Prototypes;
using Content.Server.Worldgen.Systems.Biomes;
using Content.Server.Worldgen.Systems.Debris;
using Content.Shared.EntityTable;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

// ReSharper disable CheckNamespace
namespace Content.Server.Worldgen.Systems;

public sealed partial class WorldgenMobSpawnSystem : EntitySystem
{
    [Dependency] private BiomeSelectionSystem _biomeSelection = default!;
    [Dependency] private ChunkOwnedEntitySystem _chunkOwnedEntities = default!;
    [Dependency] private EntityTableSystem _entityTable = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private WorldControllerSystem _worldController = default!;

    [SubscribeLocalEvent]
    private void OnChunkLoaded(Entity<WorldChunkComponent> ent, ref WorldChunkLoadedEvent args)
    {
        var chunk = ent.Comp;
        var biome = _biomeSelection.GetBiomeForChunk(new Entity<WorldChunkComponent?>(ent.Owner, chunk));
        if (biome is null
            || !biome.ChunkEntityTable.HasValue
            || !_prototypeManager.Resolve(biome.ChunkEntityTable, out var table))
        {
            return;
        }

        var center = WorldGen.ChunkToWorldCoordsCentered(chunk.Coordinates);
        var halfChunk = WorldGen.ChunkSize / 2f;
        foreach (var spawnProto in _entityTable.GetSpawns(table))
        {
            var position = center + new Vector2(
                _random.NextFloat(-halfChunk, halfChunk),
                _random.NextFloat(-halfChunk, halfChunk));
            _chunkOwnedEntities.GenerateEntity(spawnProto, new EntityCoordinates(chunk.Map, position));
        }
    }

    [SubscribeLocalEvent]
    private void OnDebrisLoaded(
        EntityUid uid,
        SimpleFloorPlanPopulatorComponent component,
        WorldgenDebrisPopulatedEvent args)
    {
        if (!HasComp<OwnedDebrisComponent>(uid)
            || !TryComp<MapGridComponent>(uid, out var grid))
        {
            return;
        }

        var map = _transform.GetMap(uid);
        if (map is null || !TryComp<WorldControllerComponent>(map.Value, out var controller))
            return;

        var bounds = _transform.GetWorldMatrix(uid).TransformBox(grid.LocalAABB);
        var chunkCoords = WorldGen.WorldToChunkCoords(bounds.Center).Floored();
        var chunkUid = _worldController.GetOrCreateChunk(chunkCoords, map.Value, controller);
        if (chunkUid is not { } chunk
            || !TryComp<WorldChunkComponent>(chunk, out var worldChunk))
        {
            return;
        }

        var biome = _biomeSelection.GetBiomeForChunk(new Entity<WorldChunkComponent?>(chunk, worldChunk));
        if (biome is null
            || !biome.DebrisEntityTable.HasValue
            || !_prototypeManager.Resolve(biome.DebrisEntityTable, out var table))
        {
            return;
        }

        var localBounds = grid.LocalAABB;
        foreach (var spawnProto in _entityTable.GetSpawns(table))
        {
            for (var attempt = 0; attempt < 6; attempt++)
            {
                var offset = new Vector2(
                    _random.NextFloat(localBounds.Left, localBounds.Right),
                    _random.NextFloat(localBounds.Bottom, localBounds.Top));
                var coordinates = new EntityCoordinates(uid, Vector2.Zero).Offset(offset);
                var mapCoordinates = _transform.ToMapCoordinates(coordinates);
                if (_physics.TryCollideRect(
                        Box2.FromDimensions(mapCoordinates.Position.X, mapCoordinates.Position.Y, 1, 1),
                        mapCoordinates.MapId))
                {
                    continue;
                }

                _chunkOwnedEntities.GenerateEntity(spawnProto, coordinates);
                break;
            }
        }
    }
}
