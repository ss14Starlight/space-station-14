#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Tests.Atmos;
using Content.Shared._Starlight.Genetics;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;
using Content.Shared._Starlight.Xenobiology.Genetics;
using Content.Shared.Atmos;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids.Components;
using Content.Shared.EntityTable;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Stacks;
using Content.Shared.Tests;
using Content.Shared.VendingMachines;
using Robust.Shared.Containers;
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
    [TestCase("ExtractBloodCornOil", 1f, "Blood", 1f, "Cornoil", 10f)]
    [TestCase("ExtractBloodCornOil", 2f, "Blood", 5f, "Cornoil", 100f)]
    [TestCase("ExtractPlasmaCognizine", 1f, "Plasma", 15f, "Cognizine", 1f)]
    [TestCase("ExtractPlasmaCognizine", 3f, "Plasma", 30f, "Cognizine", 6f)]
    [TestCase("ExtractBloodMutagen", 2f, "Blood", 10f, "UnstableMutagen", 10f)]
    [TestCase("ExtractBloodLeft4Zed", 2f, "Blood", 5f, "Left4Zed", 10f)]
    [TestCase("ExtractBloodEnzyme", 1f, "Blood", 3f, "Enzyme", 1f)]
    [TestCase("ExtractBloodEnzyme", 2f, "Blood", 30f, "Enzyme", 20f)]
    [TestCase("ExtractWaterFlour", 1f, "Water", 5f, "Flour", 5f)]
    [TestCase("ExtractWaterSalt", 1f, "Water", 5f, "TableSalt", 5f)]
    [TestCase("ExtractWaterPepper", 1f, "Water", 5f, "Blackpepper", 5f)]
    [TestCase("ExtractWaterFiber", 1f, "Water", 5f, "Fiber", 5f)]
    [TestCase("ExtractWaterButter", 1f, "Water", 5f, "Butter", 5f)]
    [TestCase("ExtractWaterEgg", 1f, "Water", 5f, "Egg", 5f)]
    public async Task ReagentTraitsMakePuddles(string trait, float strength, string reagent, float amount, string result, float expected)
    {
        await React([(trait, strength)], (reagent, amount));
        await Server.WaitAssertion(() =>
        {
            Assert.That(Spilled(result), Is.EqualTo(expected).Within(0.02f));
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

    [TestCase(2f, 1f, 1)]
    [TestCase(5f, 1f, 3)]
    [TestCase(15f, 2f, 18)]
    public async Task PlasmaSheetsScale(float plasma, float strength, int expected)
    {
        await React([("ExtractPlasmaSheets", strength)], ("Plasma", plasma));
        await Server.WaitAssertion(() => Assert.That(CountStacks("Plasma"), Is.EqualTo(expected)));
    }

    private HashSet<string> TableIds(string table) => Server.EntMan.System<EntityTableSystem>()
        .ListSpawns(Server.ProtoMan.Index<EntityTablePrototype>(table)).Select(spawn => spawn.spawn.Id).ToHashSet();

    /// <summary>
    /// Exotic seeds are those that the seed vendor never sells, even when hacked or emagged.
    /// </summary>
    [Test]
    public async Task ExoticSeedsAreNotSold()
    {
        await Server.WaitAssertion(() =>
        {
            var vendor = Server.ProtoMan.Index<VendingMachineInventoryPrototype>("MegaSeedServitorInventory");
            var sold = vendor.StartingInventory.Keys
                .Concat(vendor.ContrabandInventory?.Keys.AsEnumerable() ?? [])
                .Concat(vendor.EmaggedInventory?.Keys.AsEnumerable() ?? [])
                .Select(id => id.Id).ToHashSet();
            Assert.That(TableIds("SlimeRareSeedTable").Intersect(sold), Is.Empty);
            Assert.That(TableIds("SlimeCommonSeedTable").Except(sold), Is.Empty);
        });
    }

    /// <summary>
    /// Leaves out anything inside something else, since some of the food is a box with more food in it.
    /// </summary>
    private int CountPrototypes(Func<string, bool> matches) =>
        Server.EntMan.AllEntities<MetaDataComponent>().Count(e =>
            e.Comp.EntityPrototype is { } proto
            && matches(proto.ID)
            && !Server.EntMan.System<SharedContainerSystem>().IsEntityInContainer(e.Owner));

    [Test]
    public async Task PowerCellDoesNotScale()
    {
        await React([("ExtractPlasmaPowerCell", 4f)], ("Plasma", 20f));
        await Server.WaitAssertion(() => Assert.That(CountPrototypes(id => id == "PowerCellHyper"), Is.EqualTo(1)));
    }

    /// <summary>
    /// The spawned entities come from the right table, and are not deleted along with the extract.
    /// </summary>
    [TestCase("ExtractWaterDrink", 1f, "Water", 6f, "SilverSlimeDrinkTable", 1)]
    [TestCase("ExtractWaterDrink", 3f, "Water", 30f, "SilverSlimeDrinkTable", 15)]
    [TestCase("ExtractPlasmaFood", 1f, "Plasma", 6f, "SilverSlimeFoodTable", 1)]
    [TestCase("ExtractPlasmaFood", 3f, "Plasma", 30f, "SilverSlimeFoodTable", 15)]
    [TestCase("ExtractBloodCrayon", 1f, "Blood", 30f, "PyriteSlimeCrayonTable", 1)]
    [TestCase("ExtractBloodCrayon", 3f, "Blood", 1f, "PyriteSlimeCrayonTable", 3)]
    [TestCase("ExtractWaterCritter", 1f, "Water", 10f, "GoldSlimePeacefulTable", 1)]
    [TestCase("ExtractWaterCritter", 2f, "Water", 30f, "GoldSlimePeacefulTable", 6)]
    [TestCase("ExtractBloodMonster", 1f, "Blood", 10f, "GoldSlimeHostileTable", 3)]
    [TestCase("ExtractBloodMonster", 2f, "Blood", 20f, "GoldSlimeHostileTable", 12)]
    [TestCase("ExtractWaterSeed", 1f, "Water", 5f, "SlimeSeedTable", 1)]
    [TestCase("ExtractWaterSeed", 2f, "Water", 30f, "SlimeSeedTable", 12)]
    [TestCase("ExtractBloodRareSeed", 1f, "Blood", 10f, "SlimeRareSeedTable", 1)]
    [TestCase("ExtractBloodRareSeed", 2f, "Blood", 30f, "SlimeRareSeedTable", 6)]
    public async Task RandomSpawns(string trait, float strength, string reagent, float amount, string table, int expected)
    {
        await React([(trait, strength)], (reagent, amount));
        await Server.WaitAssertion(() =>
        {
            var items = TableIds(table);
            Assert.That(CountPrototypes(items.Contains), Is.EqualTo(expected));
        });
    }

    [TestCase(3f, 1f, 1)]
    [TestCase(30f, 1f, 10)]
    [TestCase(30f, 3f, 30)]
    public async Task BluespaceCrystalsScale(float plasma, float strength, int expected)
    {
        await React([("ExtractPlasmaBluespace", strength)], ("Plasma", plasma));
        await Server.WaitAssertion(() => Assert.That(CountStacks("BluespaceCrystal"), Is.EqualTo(expected)));
    }

    [TestCase(30f, 1f, 1)]
    [TestCase(1f, 3f, 3)]
    public async Task RainbowCrayonsScaleWithStrengthOnly(float plasma, float strength, int expected)
    {
        await React([("ExtractPlasmaRainbowCrayon", strength)], ("Plasma", plasma));
        await Server.WaitAssertion(() => Assert.That(CountPrototypes(id => id == "CrayonRainbow"), Is.EqualTo(expected)));
    }

    /// <summary>
    /// The explosion happens after the delay, and more plasma makes it hurt more.
    /// </summary>
    [Test]
    public async Task ExplosionScales()
    {
        var weak = await ExplosionDamage(2f);
        var strong = await ExplosionDamage(30f);
        Assert.That(weak, Is.GreaterThan(0f));
        Assert.That(strong, Is.GreaterThan(weak));
    }

    private async Task<float> ExplosionDamage(float plasma)
    {
        var map = await Pair.CreateTestMap();
        var ent = Server.EntMan;
        EntityUid extract = default, victim = default;
        await Server.WaitAssertion(() =>
        {
            extract = SpawnExtract(ent, map.GridCoords, ("ExtractPlasmaExplosion", 1f));
            victim = ent.SpawnAtPosition("GeneticSlime", map.GridCoords);
            Fill(ent, extract, "Plasma", plasma);
        });

        // The slime also gets hurt by the lack of air, so only count what happens around the explosion.
        var before = 0f;
        await Pair.RunSeconds(4.5f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(ent.EntityExists(extract));
            ent.RemoveComponent<TraitAtmosReactionComponent>(victim);
            before = ent.System<DamageableSystem>().GetTotalDamage(victim).Float();
        });

        var after = 0f;
        await Pair.RunSeconds(1f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(ent.EntityExists(extract), Is.False);
            after = ent.System<DamageableSystem>().GetTotalDamage(victim).Float();
        });
        return after - before;
    }

    /// <summary>
    /// More water makes the EMP reach further.
    /// </summary>
    [TestCase(5f, false)]
    [TestCase(20f, true)]
    public async Task EmpDrainsBatteriesInRange(float water, bool reachesFar)
    {
        var map = await Pair.CreateTestMap();
        var ent = Server.EntMan;
        EntityUid near = default, far = default;
        await Server.WaitAssertion(() =>
        {
            var extract = SpawnExtract(ent, map.GridCoords, ("ExtractWaterEmp", 1f));
            near = ent.SpawnAtPosition("PowerCellHyper", map.GridCoords);
            far = ent.SpawnEntity("PowerCellHyper", map.MapCoords.Offset(6f, 0f));
            Fill(ent, extract, "Water", water);
        });
        await Server.WaitRunTicks(3);
        await Server.WaitAssertion(() =>
        {
            var battery = ent.System<SharedBatterySystem>();
            var full = ent.GetComponent<BatteryComponent>(near).MaxCharge;
            Assert.That(battery.GetCharge(near), Is.Zero);
            Assert.That(battery.GetCharge(far), Is.EqualTo(reachesFar ? 0f : full));
            Assert.That(ent.Count<GeneticExtractComponent>(), Is.Zero);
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
public sealed class ExtractGasTest : AtmosTest
{
    /// <summary>
    /// Puts an extract filled with plasma into a room of normal air, and waits until just after the delay of 5 seconds.
    /// </summary>
    private async Task ReactInAir(string trait)
    {
        await Server.WaitAssertion(() =>
        {
            Assert.That(GetMarker(SEntMan.AllEntities<TestMarkerComponent>(), "source", out var source));
            foreach (var tile in RelevantAtmos.Comp.Tiles.Values)
            {
                if (tile.Air is not { Immutable: false } air) continue;
                air.Temperature = Atmospherics.T20C;
                air.SetMoles(Gas.Oxygen, Atmospherics.OxygenMolesStandard);
                air.SetMoles(Gas.Nitrogen, Atmospherics.NitrogenMolesStandard);
            }

            var extract = ExtractTraitTest.SpawnExtract(SEntMan, SEntMan.GetComponent<TransformComponent>(source).Coordinates, (trait, 1f));
            ExtractTraitTest.Fill(SEntMan, extract, "Plasma", 5f);
        });
        await Pair.RunSeconds(5.5f);
    }

    private float TotalMoles(Gas gas) => RelevantAtmos.Comp.Tiles.Values.Sum(t => t.Air?.GetMoles(gas) ?? 0f);

    private IEnumerable<float> Temperatures() => RelevantAtmos.Comp.Tiles.Values
        .Where(t => t.Air is { Immutable: false, TotalMoles: > 1f }).Select(t => t.Air!.Temperature);

    [Test]
    public async Task PlasmaFireBurnsInAir()
    {
        await ReactInAir("ExtractPlasmaFire");
        await Pair.RunSeconds(2f); // the atmosphere takes a moment to react
        await Server.WaitAssertion(() =>
        {
            Assert.That(TotalMoles(Gas.CarbonDioxide), Is.GreaterThan(0f));
            Assert.That(Temperatures().Max(), Is.GreaterThan(Atmospherics.FireMinimumTemperatureToExist));
        });
    }

    [Test]
    public async Task ColdGasCoolsRoom()
    {
        await ReactInAir("ExtractPlasmaColdGas");
        await Server.WaitAssertion(() =>
        {
            var before = Temperatures().Count() * Atmospherics.NitrogenMolesStandard;
            Assert.That(TotalMoles(Gas.Nitrogen), Is.EqualTo(before + 50f).Within(2f));
            Assert.That(Temperatures().Min(), Is.LessThan(Atmospherics.T20C - 10f));
            Assert.That(SEntMan.Count<GeneticExtractComponent>(), Is.Zero);
        });
    }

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
