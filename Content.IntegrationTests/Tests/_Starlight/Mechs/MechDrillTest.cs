#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Server._Starlight.Mechs;
using Content.Shared._Starlight.Mechs.Components;
using Content.Shared._Starlight.Mechs.Equipment;
using Content.Shared.Damage.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Starlight.Mechs;

[TestFixture]
public sealed class MechDrillTest
{
    [Test]
    public async Task DrillMinesRockAroundTarget()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.EntMan;
        var origin = map.GridCoords.Offset(new Vector2(0.5f, 0.5f));

        EntityUid mech = default;
        EntityUid drill = default;
        EntityUid farRock = default;
        EntityUid wall = default;
        var nearRocks = new List<EntityUid>();

        await server.WaitAssertion(() =>
        {
            var mapSystem = server.System<SharedMapSystem>();
            for (var x = -1; x <= 6; x++)
            {
                for (var y = -3; y <= 3; y++)
                {
                    mapSystem.SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            mech = entMan.SpawnAttachedTo("MechRipleyFilled", origin);
            drill = entMan.GetComponent<MechComponent>(mech).EquipmentContainer.ContainedEntities
                .First(entMan.HasComponent<MechDrillComponent>);

            for (var x = 1; x <= 3; x++)
            {
                for (var y = -1; y <= 1; y++)
                {
                    var proto = (x, y) switch
                    {
                        (2, 1) => "AsteroidRockCoal",
                        (2, _) => "AsteroidRock",
                        _ => "WallRock",
                    };
                    nearRocks.Add(entMan.SpawnAttachedTo(proto, origin.Offset(new Vector2(x, y))));
                }
            }

            farRock = entMan.SpawnAttachedTo("WallRock", origin.Offset(new Vector2(5, 0)));
            wall = entMan.SpawnAttachedTo("WallSolid", origin.Offset(new Vector2(0, -3)));
        });

        await pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            var drillSystem = server.System<MechDrillSystem>();
            var drillEnt = (drill, entMan.GetComponent<MechDrillComponent>(drill));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(drillSystem.TryDrill(drillEnt, mech, wall, mineOnly: true), Is.False);
                Assert.That(server.System<DamageableSystem>().GetTotalDamage(wall).Float(), Is.Zero);

                Assert.That(drillSystem.TryDrill(drillEnt, mech, nearRocks[4], mineOnly: true), Is.True);

                Assert.That(drillSystem.TryDrill(drillEnt, mech, farRock), Is.False);
            }
        });

        await pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            var ore = 0;
            var query = entMan.EntityQueryEnumerator<MetaDataComponent>();
            while (query.MoveNext(out var meta))
            {
                if (meta.EntityPrototype?.ID == "Coal1")
                    ore++;
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(nearRocks.All(rock => entMan.Deleted(rock)), Is.True);
                Assert.That(entMan.Deleted(farRock), Is.False);
                Assert.That(entMan.Deleted(wall), Is.False);
                Assert.That(ore, Is.Positive, "The coal vein should drop its ore.");
            }
        });

        await pair.CleanReturnAsync();
    }
}
