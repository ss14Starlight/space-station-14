#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.NPC.HTN;
using Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;
using Content.Shared._Starlight.Genetics;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;
using Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;
using Content.Shared._Starlight.Mood;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids.Components;
using Content.Shared.Storage;
using Content.Shared.Temperature.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Starlight.Genetics;

[TestFixture]
public sealed class ChemistTraitTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true };

    private EntityUid SpawnSlime(EntityCoordinates coords, string trait, float strength, float mood)
    {
        var ent = Server.EntMan;
        var slime = ent.SpawnAtPosition("GeneticSlime", coords);
        ent.RemoveComponent<HTNComponent>(slime);
        ent.RemoveComponent<TemperatureDamageComponent>(slime); // The test map has no air, so it is freezing.

        var dict = new TraitDict();
        dict.Traits[trait] = FixedPoint2.New(strength);
        var genes = ent.GetComponent<GenesComponent>(slime);
        ent.System<GenesSystem>().SetGenes((slime, genes), [ent.System<IndividualGeneSystem>().CreateGene(null, null, null, dict)]);
        ent.System<GenesSystem>().UpdateTraits((slime, genes));
        ent.System<MoodSystem>().SetValue(slime, mood);
        return slime;
    }

    /// <summary>
    /// Skips the cooldowns, then lets the effects happen.
    /// </summary>
    private async Task Trigger()
    {
        await Server.WaitPost(() =>
        {
            foreach (var (_, comp) in Server.EntMan.AllEntities<TraitAreaEffectComponent>())
            {
                foreach (var part in comp.WhenNext.Keys.ToList())
                    comp.WhenNext[part] = TimeSpan.Zero;
            }
        });
        await Server.WaitRunTicks(2);
    }

    /// <summary>
    /// The total amount of each reagent in all puddles.
    /// </summary>
    private Dictionary<string, FixedPoint2> Spilled()
    {
        var result = new Dictionary<string, FixedPoint2>();
        foreach (var puddle in Server.EntMan.AllEntities<PuddleComponent>())
        {
            if (!Server.EntMan.System<SharedSolutionContainerSystem>().TryGetSolution(puddle.Owner, puddle.Comp.SolutionName, out _, out var solution))
                continue;
            foreach (var (reagent, quantity) in solution.Contents)
                result[reagent.Prototype.Id] = result.GetValueOrDefault(reagent.Prototype.Id) + quantity;
        }

        return result;
    }

    /// <summary>
    /// The traits that slimes can get for secreting reagents, by reagent.
    /// </summary>
    private Dictionary<string, string> SecretionTraits()
    {
        var available = (GenesComponent) Server.ProtoMan.Index<EntityPrototype>("GeneticSlime").Components["Genes"].Component;
        return available.AvailableTraits
            .Select(id => Server.ProtoMan.Index<GeneticTraitPrototype>(id))
            .Where(trait => trait.Classes.Contains("Slime"))
            .SelectMany(trait => trait.Parts.OfType<TraitAreaEffectPart>()
                .SelectMany(part => part.Effects.OfType<SpillReagent>())
                .Select(effect => (Reagent: effect.Reagent.Id, trait.ID)))
            .ToDictionary(pair => pair.Reagent, pair => pair.ID);
    }

    /// <summary>
    /// There is exactly one trait for everything that a chemical dispenser synthesizes or comes with.
    /// </summary>
    [Test]
    public async Task TraitsMatchDispenser()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var ent = Server.EntMan;
            var dispenser = ent.SpawnAtPosition("ChemDispenser", map.GridCoords);
            var reagents = ent.GetComponent<ReagentDispenserComponent>(dispenser).GeneratableReagents.Keys.Select(id => id.Id).ToHashSet();
            Assert.That(reagents, Is.Not.Empty);

            var jugs = ent.GetComponent<StorageComponent>(dispenser).Container.ContainedEntities;
            Assert.That(jugs, Is.Not.Empty);
            foreach (var jug in jugs)
            {
                Assert.That(ent.System<SharedSolutionContainerSystem>().TryGetDrainableSolution(jug, out _, out var solution));
                reagents.UnionWith(solution!.Contents.Select(content => content.Reagent.Prototype.Id));
            }

            Assert.That(SecretionTraits().Keys, Is.EquivalentTo(reagents));
        });
    }

    /// <summary>
    /// Every trait makes its own reagent, far enough apart that they do not mix.
    /// </summary>
    [TestCase(80f, 15f)]
    [TestCase(0f, 0f)]
    public async Task SatisfiedSlimesMakePuddles(float mood, float expected)
    {
        var map = await Pair.CreateTestMap();
        Dictionary<string, string> traits = [];
        await Server.WaitAssertion(() =>
        {
            traits = SecretionTraits();
            var x = 0;
            foreach (var trait in traits.Values)
            {
                var tile = new Vector2i(x, 0);
                Server.EntMan.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, tile, map.Tile.Tile);
                SpawnSlime(new EntityCoordinates(map.Grid.Owner, tile.X + 0.5f, 0.5f), trait, 1f, mood);
                x += 3;
            }
        });
        await Trigger();

        await Server.WaitAssertion(() => Assert.That(Spilled(), Is.EquivalentTo(traits.Keys
            .Where(_ => expected > 0f)
            .ToDictionary(reagent => reagent, _ => FixedPoint2.New(expected)))));
    }

    /// <summary>
    /// Amounts are exact, without rounding errors in either direction. Also checks the actual cooldown.
    /// </summary>
    [TestCase(0.99f, 0f)]
    [TestCase(1.07f, 16.05f)]
    [TestCase(2.33f, 34.95f)]
    public async Task AmountScalesWithStrength(float strength, float expected)
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitPost(() =>
        {
            for (var x = -4; x <= 4; x++)
            {
                for (var y = -4; y <= 4; y++)
                    Server.EntMan.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, y), map.Tile.Tile);
            }

            SpawnSlime(new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f), "ChemistCopper", strength, 80f);
        });
        await Pair.RunSeconds(29);
        await Server.WaitAssertion(() => Assert.That(Spilled(), Is.Empty));
        await Pair.RunSeconds(2);
        await Server.WaitAssertion(() =>
            Assert.That(Spilled().GetValueOrDefault("Copper"), Is.EqualTo(FixedPoint2.FromHundredths((int) Math.Round(expected * 100f)))));
    }

    /// <summary>
    /// Anything below a hundredth is rounded up. This looks at the puddle right away, since puddles of over 20u lose a
    /// few hundredths when they spread.
    /// </summary>
    [TestCase(0.3335f, 501)] // 5.0025
    [TestCase(7.77f, 11655)]
    [TestCase(20f, 30000)]
    public async Task SpillsAreRoundedUp(float scale, int hundredths)
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var effect = new SpillReagent { Reagent = "Copper", Quantity = 15f };
            Server.EntMan.System<SharedEntityEffectsSystem>().ApplyEffect(Server.EntMan.SpawnAtPosition("GeneticSlime", map.GridCoords), effect, scale);
            Assert.That(Spilled().GetValueOrDefault("Copper"), Is.EqualTo(FixedPoint2.FromHundredths(hundredths)));
        });
    }
}
