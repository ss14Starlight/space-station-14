#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Mood;
using Content.Shared._Starlight.Weapons.Melee.Events;
using Content.Shared._Starlight.Xenobiology.Genetics;
using Content.Shared.Damage;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Stacks;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Starlight.Genetics;

[TestFixture]
public sealed class MoodTest : GameTest
{
    private const string SatisfiedGene = "debugGene5";
    private const string AgitatedGene = "debugGene6";
    private const string EatGene = "debugGene7";
    private const string SteelGene = "debugGene8";

    /// <summary>
    /// Slimes drift slightly between ticks, so values are only compared approximately.
    /// </summary>
    private const float Tolerance = 0.5f;

    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  id: MoodTestDrifter
  components:
  - type: Mood
    baseline: 10
    driftPerSecond: 100
    levels:
    - mood: Calm
      min: -100
";

    private EntityUid SpawnSlime(EntityCoordinates coords, params string[] genes)
    {
        var ent = Server.EntMan;
        var slime = ent.SpawnAtPosition("GeneticSlime", coords);
        var comp = ent.GetComponent<GenesComponent>(slime);
        foreach (var id in genes)
            ent.System<GenesSystem>().InsertGene((slime, comp), ent.System<IndividualGeneSystem>().GeneFromSample(id)!.Value);
        ent.System<GenesSystem>().UpdateTraits((slime, comp));
        return slime;
    }

    private void Bite(EntityUid slime, EntityUid target, int damage = 10)
    {
        var spec = new DamageSpecifier();
        spec.DamageDict["Cellular"] = FixedPoint2.New(damage);
        Server.EntMan.EventBus.RaiseLocalEvent(slime,
            new AfterMeleeHitEvent(new HashSet<EntityUid> { target }, slime, slime, spec, null));
    }

    private void MakeShiftsDue(EntityUid slime)
    {
        var comp = Server.EntMan.GetComponent<TraitPeriodicMoodShiftComponent>(slime);
        foreach (var key in comp.WhenNextShifts.Keys.ToList())
            comp.WhenNextShifts[key] = TimeSpan.Zero;
    }

    [Test]
    public async Task LevelsAndClamping()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var mood = Server.EntMan.System<MoodSystem>();
            var slime = SpawnSlime(map.GridCoords);

            Assert.That(mood.GetMood(slime)?.Id, Is.EqualTo("Calm"));
            foreach (var (value, expected) in new[]
                     {
                         (-100f, "Agitated"), (-50.5f, "Agitated"), (-50f, "Calm"),
                         (49.5f, "Calm"), (50f, "Satisfied"), (100f, "Satisfied"),
                     })
            {
                mood.SetValue(slime, value);
                Assert.That(mood.GetMood(slime)?.Id, Is.EqualTo(expected), $"Wrong mood at {value}");

                var message = Server.EntMan.System<ExamineSystemShared>().GetExamineText(slime, slime, out _).ToString();
                Assert.That(message, Does.Contain($"looks {expected.ToLowerInvariant()}").Or.Contain($"look {expected.ToLowerInvariant()}"));
            }

            mood.ShiftMood(slime, 500f);
            Assert.That(mood.GetValue(slime), Is.EqualTo(100f));
            mood.ShiftMood(slime, -500f);
            Assert.That(mood.GetValue(slime), Is.EqualTo(-100f));
        });
    }

    [Test]
    public async Task DriftStopsAtBaseline()
    {
        var map = await Pair.CreateTestMap();
        var mood = Server.EntMan.System<MoodSystem>();
        EntityUid above = default;
        EntityUid below = default;

        await Server.WaitAssertion(() =>
        {
            above = Server.EntMan.SpawnAtPosition("MoodTestDrifter", map.GridCoords);
            below = Server.EntMan.SpawnAtPosition("MoodTestDrifter", map.GridCoords);
            Assert.That(mood.GetValue(above), Is.EqualTo(10f));
            mood.SetValue(above, 90f);
            mood.SetValue(below, -70f);
        });

        await Server.WaitRunTicks(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(mood.GetValue(above), Is.GreaterThan(10f).And.LessThan(90f));
            Assert.That(mood.GetValue(below), Is.GreaterThan(-70f).And.LessThan(10f));
        });

        await Pair.RunSeconds(1.5f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(mood.GetValue(above), Is.EqualTo(10f));
            Assert.That(mood.GetValue(below), Is.EqualTo(10f));
        });
    }

    [Test]
    public async Task PeriodicTraitsShiftMood()
    {
        var map = await Pair.CreateTestMap();
        var ent = Server.EntMan;
        var mood = ent.System<MoodSystem>();
        EntityUid satisfied = default;
        EntityUid agitated = default;
        EntityUid both = default;
        EntityUid dead = default;

        await Server.WaitPost(() =>
        {
            satisfied = SpawnSlime(map.GridCoords, SatisfiedGene);
            agitated = SpawnSlime(map.GridCoords, AgitatedGene);
            both = SpawnSlime(map.GridCoords, SatisfiedGene, AgitatedGene);
            dead = SpawnSlime(map.GridCoords, SatisfiedGene);
            ent.System<MobStateSystem>().ChangeMobState(dead, MobState.Dead);
            foreach (var slime in new[] { satisfied, agitated, both, dead })
                MakeShiftsDue(slime);
        });

        // More than one tick, to check that overdue shifts are not made up for.
        await Server.WaitRunTicks(3);

        await Server.WaitAssertion(() =>
        {
            Assert.That(mood.GetValue(satisfied), Is.EqualTo(5f).Within(Tolerance));
            Assert.That(mood.GetValue(agitated), Is.EqualTo(-5f).Within(Tolerance));
            Assert.That(mood.GetValue(both), Is.EqualTo(0f).Within(Tolerance));
            Assert.That(mood.GetValue(dead), Is.EqualTo(0f));
        });
    }

    [Test]
    public async Task EatingLivingMobsShiftsMood()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var ent = Server.EntMan;
            var mood = ent.System<MoodSystem>();
            var slime = SpawnSlime(map.GridCoords, EatGene);
            var plain = SpawnSlime(map.GridCoords);
            var monkey = ent.SpawnAtPosition("MobMonkey", map.GridCoords);
            var wall = ent.SpawnAtPosition("WallSolid", map.GridCoords);
            ent.System<HungerSystem>().SetHunger(slime, 10f);
            ent.System<HungerSystem>().SetHunger(plain, 10f);

            Bite(slime, wall);
            Bite(slime, monkey, damage: 0);
            Assert.That(mood.GetValue(slime), Is.EqualTo(0f));

            Bite(slime, monkey);
            Bite(plain, monkey);
            Assert.That(mood.GetValue(slime), Is.EqualTo(5f));
            Assert.That(mood.GetValue(plain), Is.EqualTo(0f));

            ent.System<MobStateSystem>().ChangeMobState(monkey, MobState.Dead);
            Bite(slime, monkey);
            Assert.That(mood.GetValue(slime), Is.EqualTo(5f));
        });
    }

    /// <summary>
    /// Children get the parent's mood, including the effect of the bite that caused the split.
    /// </summary>
    [Test]
    public async Task ChildrenInheritMood()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var ent = Server.EntMan;
            var mood = ent.System<MoodSystem>();
            var slime = SpawnSlime(map.GridCoords, EatGene);
            var monkey = ent.SpawnAtPosition("MobMonkey", map.GridCoords);
            mood.SetValue(slime, 60f);
            ent.System<HungerSystem>().SetHunger(slime, 160f);

            Bite(slime, monkey);

            var children = new List<EntityUid>();
            var query = ent.EntityQueryEnumerator<GeneticSlimeComponent>();
            while (query.MoveNext(out var uid, out _))
            {
                if (uid != slime)
                    children.Add(uid);
            }

            Assert.That(children, Has.Count.EqualTo(4));
            foreach (var child in children)
                Assert.That(mood.GetValue(child), Is.EqualTo(65f));
        });
    }

    [Test]
    public async Task SteelOnlySpawnsWhileSatisfied()
    {
        var map = await Pair.CreateTestMap();
        var ent = Server.EntMan;
        var mood = ent.System<MoodSystem>();
        var timing = Server.ResolveDependency<IGameTiming>();
        EntityUid slime = default;
        TraitPeriodicItemSpawnerComponent spawner = default!;

        void MakeSpawnsDue()
        {
            foreach (var key in spawner.WhenNextSpawns.Keys.ToList())
                spawner.WhenNextSpawns[key] = TimeSpan.Zero;
        }

        int CountSteel()
        {
            var total = 0;
            var query = ent.EntityQueryEnumerator<StackComponent>();
            while (query.MoveNext(out _, out var stack))
            {
                if (stack.StackTypeId == "Steel")
                    total += stack.Count;
            }

            return total;
        }

        await Server.WaitPost(() =>
        {
            slime = SpawnSlime(map.GridCoords, SteelGene);
            spawner = ent.GetComponent<TraitPeriodicItemSpawnerComponent>(slime);
            MakeSpawnsDue();
        });
        await Server.WaitRunTicks(3);

        await Server.WaitAssertion(() =>
        {
            Assert.That(CountSteel(), Is.Zero);
            Assert.That(spawner.WhenNextSpawns.Values, Is.Not.Empty.And.All.GreaterThan(timing.CurTime));
            mood.SetValue(slime, 100f);
        });
        await Server.WaitRunTicks(3);

        await Server.WaitAssertion(() =>
        {
            Assert.That(CountSteel(), Is.Zero, "The spawn skipped while calm was made up for.");
            MakeSpawnsDue();
        });
        await Server.WaitRunTicks(3);

        await Server.WaitAssertion(() => Assert.That(CountSteel(), Is.EqualTo(5)));
    }

    [Test]
    public async Task RemovingGenesRemovesTraitComponents()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var ent = Server.EntMan;
            var genes = ent.System<GenesSystem>();
            var slime = SpawnSlime(map.GridCoords, SatisfiedGene, EatGene);
            Assert.That(ent.HasComponent<TraitPeriodicMoodShiftComponent>(slime));
            Assert.That(ent.HasComponent<TraitMoodOnEatComponent>(slime));

            var comp = ent.GetComponent<GenesComponent>(slime);
            genes.SetGenes((slime, comp), []);
            genes.UpdateTraits((slime, comp));
            Assert.That(ent.HasComponent<TraitPeriodicMoodShiftComponent>(slime), Is.False);
            Assert.That(ent.HasComponent<TraitMoodOnEatComponent>(slime), Is.False);
        });
    }
}
