using System.Collections.Generic;
using System.Numerics;
using Content.Server.Destructible;
using Content.Server.Explosion.EntitySystems;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Maps;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Starlight.Destructible;

[TestFixture]
public sealed class PlumbingDuctBreakageTest : GameTest
{
    private static readonly ProtoId<DamageTypePrototype> BluntDamageType = "Blunt";

    [Test]
    public async Task NuclearExplosionBreaksPipesOnRemovedTiles()
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entityManager = server.ResolveDependency<IEntityManager>();
        var mapSystem = entityManager.System<SharedMapSystem>();
        var tileDefinitions = server.ResolveDependency<ITileDefinitionManager>();
        var gridUid = map.GridCoords.EntityId;
        var tileIndex = Vector2i.Zero;
        var prototypes = new[]
        {
            "GasPipeHalf",
            "DisposalPipe",
            "PlumbingDuctStraight",
        };
        var entities = new EntityUid[prototypes.Length];

        await server.WaitPost(() =>
        {
            var grid = entityManager.GetComponent<MapGridComponent>(gridUid);
            mapSystem.SetTile(gridUid, grid, tileIndex, new Tile(tileDefinitions["FloorSteel"].TileId));
            for (var i = 0; i < prototypes.Length; i++)
            {
                var coordinates = new EntityCoordinates(gridUid, new Vector2(tileIndex.X + 0.5f, 0.5f));
                entities[i] = entityManager.SpawnAtPosition(prototypes[i], coordinates);
            }
        });

        await server.WaitRunTicks(1);

        await server.WaitPost(() =>
        {
            var epicenter = entityManager.System<SharedTransformSystem>().GetMapCoordinates(entities[2]);
            entityManager.System<ExplosionSystem>().QueueExplosion(
                epicenter,
                "NuclearRoundEnd",
                1000f,
                100f,
                100f,
                null,
                maxTileBreak: 3,
                addLog: false);
        });

        await server.WaitRunTicks(50);

        await server.WaitAssertion(() =>
        {
            Assert.That(entityManager.EntityExists(entities[0]), Is.False);
            Assert.That(entityManager.EntityExists(entities[1]), Is.False);

            var ductDestructible = entityManager.GetComponent<DestructibleComponent>(entities[2]);
            var ductTransform = entityManager.GetComponent<TransformComponent>(entities[2]);
            Assert.That(ductDestructible.IsBroken, Is.True);
            Assert.That(ductTransform.Anchored, Is.False);
            Assert.That(entityManager.IsQueuedForDeletion(entities[2]), Is.False);

            var brokenPrototypes = new HashSet<string>();
            var metadataQuery = entityManager.EntityQueryEnumerator<MetaDataComponent>();
            while (metadataQuery.MoveNext(out _, out var metadata))
            {
                if (metadata.EntityPrototype is { } prototype)
                    brokenPrototypes.Add(prototype.ID);
            }

            Assert.That(brokenPrototypes, Does.Contain("GasPipeBroken"));
            Assert.That(brokenPrototypes, Does.Contain("DisposalPipeBroken"));
        });
    }

    [Test]
    public async Task BreakageUnanchorsPlumbingDuct()
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entityManager = server.ResolveDependency<IEntityManager>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();

        EntityUid duct = default;
        await server.WaitPost(() => duct = entityManager.SpawnAtPosition("PlumbingDuctStraight", map.GridCoords));
        await server.WaitRunTicks(1);

        await server.WaitAssertion(() =>
        {
            var damage = new DamageSpecifier(prototypes.Index(BluntDamageType), 150);
            entityManager.System<DamageableSystem>().TryChangeDamage(duct, damage, ignoreResistances: true);

            var destructible = entityManager.GetComponent<DestructibleComponent>(duct);
            var transform = entityManager.GetComponent<TransformComponent>(duct);
            Assert.Multiple(() =>
            {
                Assert.That(destructible.IsBroken, Is.True);
                Assert.That(transform.Anchored, Is.False);
                Assert.That(entityManager.IsQueuedForDeletion(duct), Is.False);
            });
        });
    }

    [Test]
    public async Task NonExplosionTileRemovalDoesNotBreakPipes()
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entityManager = server.ResolveDependency<IEntityManager>();
        var mapSystem = entityManager.System<SharedMapSystem>();
        var gridUid = map.GridCoords.EntityId;

        var prototypes = new[]
        {
            "GasPipeHalf",
            "DisposalPipe",
            "PlumbingDuctStraight",
        };
        var entities = new EntityUid[prototypes.Length];
        var tileIndices = new Vector2i[prototypes.Length];

        await server.WaitPost(() =>
        {
            var grid = entityManager.GetComponent<MapGridComponent>(gridUid);
            var floor = new Tile(1);
            for (var i = 0; i < prototypes.Length; i++)
            {
                tileIndices[i] = new Vector2i(i, 0);
                mapSystem.SetTile(gridUid, grid, tileIndices[i], floor);
                var coordinates = new EntityCoordinates(gridUid, new Vector2(i + 0.5f, 0.5f));
                entities[i] = entityManager.SpawnAtPosition(prototypes[i], coordinates);
            }
        });

        await server.WaitRunTicks(1);

        await server.WaitAssertion(() =>
        {
            var grid = entityManager.GetComponent<MapGridComponent>(gridUid);
            var candidates = entityManager.System<EntityLookupSystem>()
                .GetLocalEntitiesIntersecting(gridUid, tileIndices, LookupFlags.Uncontained);
            foreach (var entity in entities)
                Assert.That(candidates, Does.Contain(entity));

            var removedTiles = new List<(Vector2i GridIndices, Tile Tile)>();
            foreach (var tile in tileIndices)
                removedTiles.Add((tile, Tile.Empty));

            mapSystem.SetTiles(gridUid, grid, removedTiles);

            Assert.That(entityManager.IsQueuedForDeletion(entities[0]), Is.False);
            Assert.That(entityManager.IsQueuedForDeletion(entities[1]), Is.False);

            var ductDestructible = entityManager.GetComponent<DestructibleComponent>(entities[2]);
            var ductTransform = entityManager.GetComponent<TransformComponent>(entities[2]);
            Assert.That(ductDestructible.IsBroken, Is.False);
            Assert.That(ductTransform.Anchored, Is.False);
        });
    }
}
