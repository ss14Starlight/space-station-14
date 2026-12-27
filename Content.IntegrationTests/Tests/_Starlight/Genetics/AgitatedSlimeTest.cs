#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._Starlight.NPC.Components;
using Content.Server.Atmos.Components;
using Content.Server.Body.Components;
using Content.Server.Gravity;
using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.Mood;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Gravity;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Temperature.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Starlight.Genetics;

[TestFixture]
[EnsureCVar(Side.Server, typeof(StarlightCCVars), nameof(StarlightCCVars.DisablePathfinding), false)]
public sealed class AgitatedSlimeTest : GameTest
{
    private const float Agitated = -100f;
    private const float Calm = 0f;

    private EntityUid _slime;
    private EntityUid _target;

    /// <summary>
    /// Spawns a slime three tiles away from a target, on a floor with gravity.
    /// </summary>
    private async Task Setup(string target, float mood)
    {
        var map = await Pair.CreateTestMap();

        await Server.WaitPost(() =>
        {
            var ent = Server.EntMan;
            var maps = ent.System<SharedMapSystem>();
            for (var x = -2; x <= 5; x++)
            {
                for (var y = -2; y <= 2; y++)
                    maps.SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, y), map.Tile.Tile);
            }

            var gravity = ent.EnsureComponent<GravityComponent>(map.Grid.Owner);
            ent.System<GravitySystem>().EnableGravity(map.Grid.Owner, gravity);
            gravity.Inherent = true;

            _target = ent.SpawnAtPosition(target, new EntityCoordinates(map.Grid.Owner, 3.5f, 0.5f));
        });

        // Let the pathfinder process the new tiles.
        await Pair.RunSeconds(1);

        await Server.WaitPost(() =>
        {
            var ent = Server.EntMan;
            _slime = ent.SpawnAtPosition("GeneticSlime", new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f));

            // There is no player nearby to keep its AI awake.
            ent.EnsureComponent<NPCProximitySleepExemptComponent>(_slime);

            // The test map has no air.
            ent.RemoveComponent<TemperatureDamageComponent>(_slime);
            ent.RemoveComponent<BarotraumaComponent>(_slime);
            ent.RemoveComponent<RespiratorComponent>(_slime);

            // Hungry enough that biting a mob does not make it split.
            ent.System<HungerSystem>().SetHunger(_slime, 10f);
            ent.System<MoodSystem>().SetValue(_slime, mood);
        });
    }

    private FixedPoint2 TargetDamage() => Server.EntMan.System<DamageableSystem>().GetTotalDamage(_target);

    [TestCase("WallSolid")]
    [TestCase("WallReinforced")]
    [TestCase("Window")]
    [TestCase("ReinforcedWindow")]
    [TestCase("Table")]
    public async Task AttacksStructuresWhileAgitated(string target)
    {
        await Setup(target, Agitated);
        await Pair.RunSeconds(8);

        await Server.WaitAssertion(() =>
            Assert.That(Server.EntMan.Deleted(_target) || TargetDamage() > FixedPoint2.Zero, $"{target} was not damaged"));
    }

    [Test]
    public async Task OnlyMobsGiveNutrition()
    {
        await Setup("WallReinforced", Agitated);

        float Hunger() => Server.EntMan.System<HungerSystem>().GetHunger(Server.EntMan.GetComponent<HungerComponent>(_slime));

        // High enough to not reach zero, so that any gain shows.
        await Server.WaitPost(() => Server.EntMan.System<HungerSystem>().SetHunger(_slime, 100f));
        await Pair.RunSeconds(6);

        var before = 0f;
        await Server.WaitAssertion(() =>
        {
            Assert.That(TargetDamage(), Is.GreaterThan(FixedPoint2.Zero));
            before = Hunger();
            Assert.That(before, Is.LessThan(100f));

            var coords = Server.EntMan.GetComponent<TransformComponent>(_slime).Coordinates;
            Server.EntMan.SpawnAtPosition("MobHuman", coords.Offset(new System.Numerics.Vector2(-0.7f, 0f)));
        });
        await Pair.RunSeconds(4);

        await Server.WaitAssertion(() => Assert.That(Hunger(), Is.GreaterThan(before)));
    }

    [TestCase("WallSolid", Calm)]
    [TestCase("WallSolid", 100f)]
    [TestCase("Crowbar", Agitated)]
    public async Task LeavesTargetAlone(string target, float mood)
    {
        await Setup(target, mood);

        // There is briefly no plan whenever one finishes, so a single check is not enough.
        var planned = false;
        for (var i = 0; i < 16; i++)
        {
            await Pair.RunSeconds(0.5f);
            await Server.WaitPost(() => planned |= Server.EntMan.GetComponent<HTNComponent>(_slime).Plan != null);
        }

        await Server.WaitAssertion(() =>
        {
            Assert.That(planned, "The slime's AI is not running");
            Assert.That(TargetDamage(), Is.EqualTo(FixedPoint2.Zero));
        });
    }

    [Test]
    public async Task StopsWhenCalmed()
    {
        await Setup("WallReinforced", Agitated);
        await Pair.RunSeconds(8);

        FixedPoint2 damage = default;
        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.EntMan.HasComponent<NPCMeleeCombatComponent>(_slime));
            Assert.That(TargetDamage(), Is.GreaterThan(FixedPoint2.Zero));
            Server.EntMan.System<MoodSystem>().SetValue(_slime, Calm);
        });

        // A bite may still land before the AI's next update.
        await Server.WaitRunTicks(3);
        await Server.WaitPost(() => damage = TargetDamage());
        await Pair.RunSeconds(4);

        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.EntMan.HasComponent<NPCMeleeCombatComponent>(_slime), Is.False);
            Assert.That(TargetDamage(), Is.EqualTo(damage));
        });
    }

    // Not exactly 1: the shared melee AI can fail to plan at precisely its melee range due to rounding.
    [TestCase(0.7f)]
    [TestCase(1.3f)]
    [TestCase(2f)]
    public async Task PrefersHostilesOverStructures(float distance)
    {
        await Setup("WallReinforced", Agitated);
        await Pair.RunSeconds(5);

        EntityUid human = default;
        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.EntMan.GetComponent<NPCMeleeCombatComponent>(_slime).Target, Is.EqualTo(_target));
            var coords = Server.EntMan.GetComponent<TransformComponent>(_slime).Coordinates;
            human = Server.EntMan.SpawnAtPosition("MobHuman", coords.Offset(new System.Numerics.Vector2(-distance, 0f)));
        });
        await Pair.RunSeconds(2);

        await Server.WaitAssertion(() =>
            Assert.That(Server.EntMan.GetComponent<NPCMeleeCombatComponent>(_slime).Target, Is.EqualTo(human)));
    }
}
