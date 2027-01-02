#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._Starlight.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.Genetics;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Xenobiology.Genetics;
using Content.Shared.Botany.Components;
using Content.Shared.Botany.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Stacks;
using Content.Shared.Temperature.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Starlight.Genetics;

[TestFixture]
[EnsureCVar(Side.Server, typeof(StarlightCCVars), nameof(StarlightCCVars.DisablePathfinding), false)]
public sealed class FarmerTraitTest : GameTest
{
    private EntityUid _grid;
    private EntityUid _slime;

    private EntityCoordinates At(float x) => new(_grid, new Vector2(x + 0.5f, 0.5f));

    /// <summary>
    /// Spawns a slime with only the given traits on a strip of floor. It has no AI by default, so it stays in place.
    /// </summary>
    private async Task Setup(bool ai, params (string Trait, float Strength)[] traits)
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitPost(() =>
        {
            var ent = Server.EntMan;
            _grid = map.Grid.Owner;
            for (var x = -2; x <= 8; x++)
            {
                for (var y = -2; y <= 2; y++)
                    ent.System<SharedMapSystem>().SetTile(_grid, map.Grid.Comp, new Vector2i(x, y), map.Tile.Tile);
            }
        });
        // Let the pathfinder process the new tiles.
        if (ai)
            await Pair.RunSeconds(1);

        await Server.WaitPost(() =>
        {
            var ent = Server.EntMan;
            _slime = ent.SpawnAtPosition("GeneticSlime", At(0));
            ent.EnsureComponent<NPCProximitySleepExemptComponent>(_slime);
            if (!ai)
                ent.RemoveComponent<HTNComponent>(_slime);

            // The test map has no air, so it is freezing.
            ent.RemoveComponent<TemperatureDamageComponent>(_slime);
            ent.System<HungerSystem>().SetHunger(_slime, 10f);
            SetTraits(traits);
        });
    }

    private void SetTraits(params (string Trait, float Strength)[] traits)
    {
        var ent = Server.EntMan;
        var dict = new TraitDict();
        foreach (var (trait, strength) in traits)
            dict.Traits[trait] = FixedPoint2.New(strength);

        var genes = ent.GetComponent<GenesComponent>(_slime);
        ent.System<GenesSystem>().SetGenes((_slime, genes), [ent.System<IndividualGeneSystem>().CreateGene(null, null, null, dict)]);
        ent.System<GenesSystem>().UpdateTraits((_slime, genes));
    }

    /// <summary>
    /// Skips the cooldowns, then lets the effects happen.
    /// </summary>
    private async Task Trigger()
    {
        await Server.WaitPost(() =>
        {
            var comp = Server.EntMan.GetComponent<TraitAreaEffectComponent>(_slime);
            foreach (var part in comp.WhenNext.Keys.ToList())
                comp.WhenNext[part] = TimeSpan.Zero;
        });
        await Server.WaitRunTicks(2);
    }

    private (EntityUid Tray, EntityUid Plant) SpawnPlant(float x)
    {
        var ent = Server.EntMan;
        var tray = ent.SpawnAtPosition("hydroponicsTray", At(x));
        var plant = ent.SpawnAtPosition("WheatPlants", At(x));
        ent.System<PlantTraySystem>().PlantingPlantInTray(tray, plant);

        // Otherwise, it would grow right away.
        var holder = ent.GetComponent<PlantHolderComponent>(plant);
        holder.LastCycle = Server.Timing.CurTime;
        holder.NextUpdate = holder.LastCycle + holder.CycleDelay;
        return (tray, plant);
    }

    private int Stage(EntityUid plant) => Server.EntMan.System<PlantSystem>().GetGrowthStageValue(plant);

    private int Spesos() =>
        Server.EntMan.AllEntities<StackComponent>().Where(s => s.Comp.StackTypeId == "Credit").Sum(s => s.Comp.Count);

    [TestCase(1f, 1)]
    [TestCase(2.9f, 2)]
    [TestCase(50f, 50)]
    public async Task CropsAdvanceByStages(float strength, int stages)
    {
        await Setup(false, ("FarmerCropGrowth", strength));
        EntityUid near = default, far = default;
        int before = 0, farBefore = 0;
        await Server.WaitPost(() =>
        {
            near = SpawnPlant(1).Plant;
            far = SpawnPlant(5).Plant;
            before = Stage(near);
            farBefore = Stage(far);
        });
        await Trigger();

        await Server.WaitAssertion(() =>
        {
            var max = Server.EntMan.GetComponent<PlantComponent>(near).GrowthStages;
            var holder = Server.EntMan.GetComponent<PlantHolderComponent>(near);
            Assert.That(Stage(near), Is.EqualTo(Math.Min(before + stages, max)));
            Assert.That(holder.LastHarvest, Is.EqualTo(holder.Age), "The skipped growth counts towards the harvest");
            Assert.That(Stage(far), Is.EqualTo(farBefore));
        });
    }

    [Test]
    public async Task CropRadiusBonus()
    {
        await Setup(false, ("FarmerCropGrowth", 1f), ("FarmerCropGrowthRadius", 6f));
        EntityUid plant = default;
        var before = 0;
        await Server.WaitPost(() =>
        {
            plant = SpawnPlant(5).Plant;
            before = Stage(plant);
        });
        await Trigger();
        await Server.WaitAssertion(() => Assert.That(Stage(plant), Is.EqualTo(before + 1)));
    }

    [TestCase("FarmerPestkiller", 2f, 5f, 0f)]
    [TestCase("FarmerWeedkiller", 2f, 0f, 5f)]
    [TestCase("FarmerWeedpocalypse", 1f, 7f, 5f)]
    [TestCase("FarmerWeedpocalypse", 3f, 10f, 5f)]
    public async Task TraysAreAdjusted(string trait, float strength, float weeds, float pests)
    {
        await Setup(false, (trait, strength));
        EntityUid planted = default, empty = default, far = default;
        await Server.WaitPost(() =>
        {
            planted = SpawnPlant(1).Tray;
            empty = Server.EntMan.SpawnAtPosition("hydroponicsTray", At(-1));
            far = Server.EntMan.SpawnAtPosition("hydroponicsTray", At(5));
            foreach (var tray in new[] { planted, empty, far })
            {
                Server.EntMan.System<PlantTraySystem>().AdjustWeed(tray, 5f);
                Server.EntMan.System<PlantTraySystem>().AdjustPest(tray, 5f);
            }
        });
        await Trigger();

        await Server.WaitAssertion(() =>
        {
            foreach (var (tray, expectedWeeds, expectedPests) in new[] { (planted, weeds, pests), (empty, weeds, pests), (far, 5f, 5f) })
            {
                var comp = Server.EntMan.GetComponent<PlantTrayComponent>(tray);
                // Trays can grow some by themselves
                Assert.That(comp.WeedLevel, Is.EqualTo(expectedWeeds).Within(0.6f));
                Assert.That(comp.PestLevel, Is.EqualTo(expectedPests).Within(0.6f));
            }
        });
    }

    [Test]
    public async Task PlantsMutate()
    {
        await Setup(false, ("FarmerMutation", 3f));
        EntityUid near = default, far = default;
        await Server.WaitPost(() =>
        {
            near = SpawnPlant(1).Plant;
            far = SpawnPlant(6).Plant;
        });
        await Trigger();

        await Server.WaitAssertion(() =>
        {
            float Level(EntityUid plant) => Server.EntMan.GetComponent<PlantHolderComponent>(plant).MutationLevels.GetValueOrDefault("RandomPlantMutations");
            Assert.That(Level(near), Is.EqualTo(5f));
            Assert.That(Level(far), Is.Zero);
        });
    }

    [Test]
    public async Task KudzuDoesNotPileUp()
    {
        await Setup(false, ("FarmerKudzu", 8f));
        await Trigger();
        await Server.WaitAssertion(() => Assert.That(CountPrototype("Kudzu"), Is.EqualTo(1)));
        await Trigger();
        await Server.WaitAssertion(() =>
        {
            var tiles = Server.EntMan.AllEntities<TransformComponent>()
                .Where(e => Server.EntMan.GetComponent<MetaDataComponent>(e).EntityPrototype?.ID == "Kudzu")
                .Select(e => e.Comp.Coordinates).ToList();
            Assert.That(tiles, Is.Unique);
        });
    }

    private int CountPrototype(string id) =>
        Server.EntMan.AllEntities<MetaDataComponent>().Count(e => e.Comp.EntityPrototype?.ID == id);

    /// <summary>
    /// Also checks the actual cooldown, unlike the other tests.
    /// </summary>
    [Test]
    public async Task ProduceTurnsIntoSpesos()
    {
        await Setup(false, ("FarmerMoney", 4.5f));
        EntityUid tomato = default, far = default;
        await Server.WaitPost(() =>
        {
            var ent = Server.EntMan;
            ent.SpawnAtPosition("WheatBushel", At(0));
            ent.SpawnAtPosition("WheatBushel", At(0.5f));
            tomato = ent.SpawnAtPosition("MobTomatoKiller", At(-0.5f));
            ent.RemoveComponent<HTNComponent>(tomato);
            far = ent.SpawnAtPosition("WheatBushel", At(4));
        });
        await Pair.RunSeconds(9);
        await Server.WaitAssertion(() => Assert.That(Spesos(), Is.Zero));
        await Pair.RunSeconds(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(Spesos(), Is.EqualTo(8));
            Assert.That(CountPrototype("WheatBushel"), Is.EqualTo(1));
            Assert.That(Server.EntMan.EntityExists(far));
            Assert.That(Server.EntMan.EntityExists(tomato));
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task OnlyOmnivoresEatProduce(bool omnivore)
    {
        await Setup(true, omnivore ? [("FarmerOmnivore", 2f)] : []);
        var before = 0f;
        await Server.WaitPost(() =>
        {
            Server.EntMan.SpawnAtPosition("WheatBushel", At(4));
            before = Hunger();
        });
        await Pair.RunSeconds(8);

        await Server.WaitAssertion(() =>
        {
            Assert.That(CountPrototype("WheatBushel"), Is.EqualTo(omnivore ? 0 : 1));
            Assert.That(Hunger(), omnivore ? Is.GreaterThan(before) : Is.LessThanOrEqualTo(before));
        });
    }

    private float Hunger() => Server.EntMan.System<HungerSystem>().GetHunger(Server.EntMan.GetComponent<HungerComponent>(_slime));

    [Test]
    public async Task EatingProduceSplitsSlimes()
    {
        await Setup(false, ("FarmerOmnivore", 2f));
        await Server.WaitAssertion(() =>
        {
            var ent = Server.EntMan;
            ent.System<HungerSystem>().SetHunger(_slime, 195f);
            var wheat = ent.SpawnAtPosition("WheatBushel", At(0));
            var comp = ent.GetComponent<GeneticSlimeComponent>(_slime);
            Assert.That(ent.System<GeneticSlimeSystem>().TryEatProduce((_slime, comp), wheat));
        });
        await Server.WaitRunTicks(2);
        await Server.WaitAssertion(() => Assert.That(CountPrototype("GeneticSlime"), Is.EqualTo(4)));
    }

    [Test]
    public async Task ComponentsAreRemovedWithTraits()
    {
        await Setup(false, ("FarmerOmnivore", 2f), ("FarmerCropGrowth", 1f));
        await Server.WaitAssertion(() =>
        {
            var ent = Server.EntMan;
            Assert.That(ent.HasComponent<TraitOmnivoreComponent>(_slime));
            Assert.That(ent.HasComponent<TraitAreaEffectComponent>(_slime));
            SetTraits(("FarmerCropGrowth", 0.5f), ("FarmerOmnivore", 1.9f), ("FarmerCropGrowthRadius", 2f));
            Assert.That(ent.HasComponent<TraitOmnivoreComponent>(_slime), Is.False);
            Assert.That(ent.HasComponent<TraitAreaEffectComponent>(_slime), Is.False);
        });
    }
}
