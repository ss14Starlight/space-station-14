#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Tests.Atmos;
using Content.Shared._Starlight.Genetics;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;
using Content.Shared._Starlight.Xenobiology.Genetics;
using Content.Shared.Atmos;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids.Components;
using Content.Shared.Stacks;
using Content.Shared.Tests;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Starlight.Genetics;

[TestFixture]
public sealed class ExtractTraitTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true };

    public static EntityUid SpawnExtract(IEntityManager ent, EntityCoordinates coords, params (string Trait, float Strength)[] traits)
    {
        var extract = ent.SpawnAtPosition("GeneticSlimeExtract", coords);
        var comp = ent.GetComponent<GenesComponent>(extract);
        var dict = new TraitDict();
        foreach (var (trait, strength) in traits)
            dict.Traits[trait] = FixedPoint2.New(strength);

        ent.System<GenesSystem>().SetGenes((extract, comp), [ent.System<IndividualGeneSystem>().CreateGene(null, null, null, dict)]);
        ent.System<GenesSystem>().UpdateTraits((extract, comp));
        return extract;
    }

    public static void Fill(IEntityManager ent, EntityUid extract, string reagent, float amount)
    {
        var solutions = ent.System<SharedSolutionContainerSystem>();
        Assert.That(solutions.TryGetRefillableSolution(extract, out var solution, out _));
        Assert.That(solutions.TryAddReagent(solution!.Value, reagent, FixedPoint2.New(amount)));
    }

    /// <summary>
    /// Fills an extract, lets it react, and checks that this deleted it.
    /// </summary>
    private async Task React((string Trait, float Strength)[] traits, params (string Reagent, float Amount)[] reagents)
    {
        var map = await Pair.CreateTestMap();
        EntityUid extract = default;
        await Server.WaitAssertion(() =>
        {
            extract = SpawnExtract(Server.EntMan, map.GridCoords, traits);
            foreach (var (reagent, amount) in reagents)
                Fill(Server.EntMan, extract, reagent, amount);
        });
        await Server.WaitRunTicks(3);
        Assert.That(Server.EntMan.EntityExists(extract), Is.False);
    }

    /// <summary>
    /// The amount of a reagent in all puddles.
    /// </summary>
    private float Spilled(string reagent)
    {
        var ent = Server.EntMan;
        var total = 0f;
        foreach (var puddle in ent.AllEntities<PuddleComponent>())
        {
            if (ent.System<SharedSolutionContainerSystem>().TryGetSolution(puddle.Owner, puddle.Comp.SolutionName, out _, out var solution))
                total += solution.GetTotalPrototypeQuantity(reagent).Float();
        }

        return total;
    }

    private int CountStacks(string type) =>
        Server.EntMan.AllEntities<StackComponent>().Where(s => s.Comp.StackTypeId == type).Sum(s => s.Comp.Count);

    [TestCase("ExtractWaterEpinephrine", 1f, "Water", 10f, "Epinephrine", 10f)]
    [TestCase("ExtractWaterEpinephrine", 2f, "Water", 10f, "Epinephrine", 20f)]
    [TestCase("ExtractBloodCapsaicin", 1.5f, "Blood", 5f, "CapsaicinOil", 15f)]
    [TestCase("ExtractBloodOmnizine", 2f, "Blood", 10f, "Omnizine", 10f)]
    [TestCase("ExtractPlasmaFrostOil", 1f, "Plasma", 5f, "FrostOil", 10f)]
    public async Task ReagentTraitsMakePuddles(string trait, float strength, string reagent, float amount, string result, float expected)
    {
        await React([(trait, strength)], (reagent, amount));
        await Server.WaitAssertion(() =>
        {
            Assert.That(Spilled(result), Is.EqualTo(expected).Within(0.1f));
            Assert.That(Spilled(reagent), Is.Zero);
        });
    }

    [TestCase(1f, 1f, 3)]
    [TestCase(1f, 20f, 3)]
    [TestCase(2.5f, 1f, 7)]
    public async Task MonkeyCubesScaleWithStrengthOnly(float strength, float blood, int expected)
    {
        await React([("ExtractBloodMonkeyCubes", strength)], ("Blood", blood));
        await Server.WaitAssertion(() => Assert.That(
            Server.EntMan.GetEntities().Count(uid => Server.EntMan.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID == "MonkeyCube"),
            Is.EqualTo(expected)));
    }

    [TestCase("ExtractWaterGlass", "Water", 5f, 1f, "ReinforcedGlass", 5, "Glass", 15)]
    [TestCase("ExtractWaterGlass", "Water", 20f, 1f, "ReinforcedGlass", 20, "Glass", 60)]
    [TestCase("ExtractPlasmaMetal", "Plasma", 5f, 2f, "Plasteel", 10, "Steel", 30)]
    public async Task SheetTraits(string trait, string reagent, float amount, float strength, string first, int firstCount, string second, int secondCount)
    {
        await React([(trait, strength)], (reagent, amount));
        await Server.WaitAssertion(() =>
        {
            Assert.That(CountStacks(first), Is.EqualTo(firstCount));
            Assert.That(CountStacks(second), Is.EqualTo(secondCount));
        });
    }

    /// <summary>
    /// The new slime has exactly the extract's genes, and not those that slimes usually start with.
    /// </summary>
    [Test]
    public async Task SlimeHasSameGenes()
    {
        var map = await Pair.CreateTestMap();
        var ent = Server.EntMan;
        var genes = new HashSet<EntityUid>();
        await Server.WaitAssertion(() =>
        {
            var extract = SpawnExtract(ent, map.GridCoords, ("ExtractPlasmaSlime", 3f), ("MoodPeriodicSatisfied", 1f));
            genes.UnionWith(ent.GetComponent<GenesComponent>(extract).Genes);
            Fill(ent, extract, "Plasma", 10f);
        });
        await Server.WaitRunTicks(3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(ent.Count<GeneticExtractComponent>(), Is.Zero);
            var slime = ent.AllEntities<GeneticSlimeComponent>().Single();
            Assert.That(ent.GetComponent<GenesComponent>(slime).Genes, Is.EquivalentTo(genes));
        });

        // The genes must not get cleaned up along with the extract.
        await Server.WaitRunTicks(Server.Timing.TickRate * 21);
        await Server.WaitAssertion(() => Assert.That(genes, Is.All.Matches<EntityUid>(gene => ent.EntityExists(gene))));
    }

    [TestCase("ExtractWaterSmoke", 5f, 10)]
    [TestCase("ExtractWaterSmoke", 25f, 30)]
    [TestCase("ExtractWaterFoam", 25f, 50)]
    public async Task CloudsCarryOtherReagents(string trait, float water, int spread)
    {
        await React([(trait, 1f)], ("Omnizine", 4f), ("Water", water));
        await Server.WaitAssertion(() =>
        {
            var ent = Server.EntMan;
            var clouds = ent.AllEntities<SmokeComponent>().ToList();
            Assert.That(clouds, Is.Not.Empty);
            foreach (var cloud in clouds)
            {
                Assert.That(ent.System<SharedSolutionContainerSystem>().TryGetSolution(cloud.Owner, SmokeComponent.SolutionName, out _, out var solution));
                Assert.That(solution!.GetTotalPrototypeQuantity("Omnizine"), Is.EqualTo(FixedPoint2.New(4)));
                Assert.That(solution.GetTotalPrototypeQuantity("Water"), Is.EqualTo(FixedPoint2.Zero));
            }

            // The test map only has a single tile, so the cloud could not spread yet.
            Assert.That(clouds.Single().Comp.SpreadAmount, Is.EqualTo(spread));
        });
    }

    /// <summary>
    /// Nothing happens below the minimum, or for a different reagent.
    /// </summary>
    [Test]
    public async Task NeedsEnoughOfTheRightReagent()
    {
        var map = await Pair.CreateTestMap();
        var ent = Server.EntMan;
        EntityUid extract = default;
        await Server.WaitAssertion(() =>
        {
            extract = SpawnExtract(ent, map.GridCoords, ("ExtractWaterSmoke", 5f), ("ExtractBloodOmnizine", 0.5f));
            Fill(ent, extract, "Water", 4f);
            Fill(ent, extract, "Blood", 10f); // the trait for this is below the threshold
            Fill(ent, extract, "Plasma", 10f);
        });
        await Server.WaitRunTicks(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(ent.EntityExists(extract));
            Fill(ent, extract, "Water", 1f);
        });
        await Server.WaitRunTicks(3);
        Assert.That(ent.EntityExists(extract), Is.False);
    }

    [Test]
    public async Task TraitsWithSameReagentAllHappen()
    {
        await React([("ExtractWaterEpinephrine", 1f), ("ExtractWaterGlass", 1f)], ("Water", 5f));
        await Server.WaitAssertion(() =>
        {
            Assert.That(Spilled("Epinephrine"), Is.EqualTo(5f).Within(0.1f));
            Assert.That(CountStacks("Glass"), Is.EqualTo(15));
        });
    }
}

[TestFixture]
public sealed class ExtractFireTest : AtmosTest
{
    protected override ResPath? TestMapPath => new("Maps/Test/Atmospherics/tile_atmosphere_test_room.yml");

    /// <summary>
    /// The fire starts after the delay, even if another trait has already used up the extract by then.
    /// </summary>
    [Test]
    public async Task PlasmaFireIsDelayed()
    {
        EntityUid extract = default;
        EntityUid source = default;
        await Server.WaitAssertion(() =>
        {
            Assert.That(GetMarker(SEntMan.AllEntities<TestMarkerComponent>(), "source", out source));
            extract = ExtractTraitTest.SpawnExtract(SEntMan, SEntMan.GetComponent<TransformComponent>(source).Coordinates,
                ("ExtractPlasmaFire", 1f), ("ExtractPlasmaMetal", 1f));
            ExtractTraitTest.Fill(SEntMan, extract, "Plasma", 5f);
        });

        await Pair.RunSeconds(4);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(extract));
            Assert.That(SEntMan.AllEntities<StackComponent>().Where(s => s.Comp.StackTypeId == "Steel").Sum(s => s.Comp.Count), Is.EqualTo(15));
            Assert.That(GetGridMoles(RelevantAtmos), Is.Zero);
        });

        await Pair.RunSeconds(3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(extract), Is.False);
            Assert.That(GetGridMoles(RelevantAtmos), Is.GreaterThan(1f));
            // Burning is the only thing that makes this gas.
            Assert.That(RelevantAtmos.Comp.Tiles.Values.Sum(t => t.Air?.GetMoles(Gas.CarbonDioxide) ?? 0f), Is.GreaterThan(0f));
        });
    }
}
