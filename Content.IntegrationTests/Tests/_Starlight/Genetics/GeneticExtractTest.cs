#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared._Starlight.Genetics;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;
using Content.Shared._Starlight.Xenobiology;
using Content.Shared._Starlight.Xenobiology.Genetics;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Robust.Client.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Starlight.Genetics;

[TestFixture]
public sealed class GeneticExtractTest : GameTest
{
    private const string Extract = "GeneticSlimeExtract";

    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true };

    private Color ClientColor(EntityUid serverUid)
    {
        var uid = Client.EntMan.GetEntity(Server.EntMan.GetNetEntity(serverUid));
        var sprites = Client.EntMan.System<SpriteSystem>();
        var sprite = Client.EntMan.GetComponent<SpriteComponent>(uid);
        Assert.That(sprites.LayerMapTryGet((uid, sprite), GenomeColorLayers.Body, out var layer, false));
        return sprite[layer].Color;
    }

    /// <summary>
    /// An extract made by the processor has the color of the slime it came from, and one without genes has the
    /// color of an empty genome.
    /// </summary>
    [Test]
    public async Task ProcessedExtractMatchesSlimeColor()
    {
        var map = await Pair.CreateTestMap();
        var ent = Server.EntMan;
        EntityUid slime = default, empty = default;

        await Server.WaitAssertion(() =>
        {
            var genes = ent.System<GenesSystem>();
            slime = ent.SpawnAtPosition("GeneticSlime", map.GridCoords);
            empty = ent.SpawnAtPosition(Extract, map.GridCoords);
            var gene = ent.System<IndividualGeneSystem>().CreateGene(null, null, null,
                new TraitDict(new Dictionary<ProtoId<GeneticTraitPrototype>, FixedPoint2> { ["MoodPeriodicSatisfied"] = 3f }));
            var comp = ent.GetComponent<GenesComponent>(slime);
            genes.InsertGene((slime, comp), gene);
            genes.UpdateTraits((slime, comp));
        });
        await Pair.RunTicksSync(5);

        Color slimeColor = default;
        await Client.WaitAssertion(() =>
        {
            slimeColor = ClientColor(slime);
            Assert.That(slimeColor, Is.Not.EqualTo(GeneticColor.EmptyGenomeColor));
            Assert.That(ClientColor(empty), Is.EqualTo(GeneticColor.EmptyGenomeColor));
        });

        await Server.WaitAssertion(() =>
        {
            ent.DeleteEntity(empty);
            var processor = ent.SpawnEntity(null, map.GridCoords);
            var comp = ent.AddComponent<SlimeProcessorComponent>(processor);
            var containers = ent.System<SharedContainerSystem>();
            comp.SlimeContainer = containers.EnsureContainer<Container>(processor, SlimeProcessorComponent.SlimeContainerName);
            Assert.That(containers.Insert(slime, comp.SlimeContainer));
            comp.ProcessingTime = System.TimeSpan.Zero;
            ent.System<SlimeProcessorSystem>().EnableProcessing((processor, comp));
        });
        await Pair.RunTicksSync(10);

        EntityUid extract = default;
        await Server.WaitAssertion(() =>
            extract = ent.AllEntities<GeneticExtractComponent>().Single().Owner);
        await Client.WaitAssertion(() => Assert.That(ClientColor(extract), Is.EqualTo(slimeColor)));
    }

    /// <summary>
    /// Extracts can be filled and emptied like a beaker, and hold half as much.
    /// </summary>
    [Test]
    public async Task ExtractHoldsHalfABeaker()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var ent = Server.EntMan;
            var solutions = ent.System<SharedSolutionContainerSystem>();
            var extract = ent.SpawnAtPosition(Extract, map.GridCoords);
            var beaker = ent.SpawnAtPosition("Beaker", map.GridCoords);

            Assert.That(solutions.TryGetRefillableSolution(extract, out var refill, out var solution));
            Assert.That(solutions.TryGetRefillableSolution(beaker, out _, out var beakerSolution));
            Assert.That(solution!.MaxVolume, Is.EqualTo(FixedPoint2.New(30)));
            Assert.That(solution.MaxVolume * 2, Is.EqualTo(beakerSolution!.MaxVolume));

            solutions.TryAddReagent(refill!.Value, "Water", 50, out var accepted);
            Assert.That(accepted, Is.EqualTo(FixedPoint2.New(30)));
            Assert.That(solutions.TryGetDrainableSolution(extract, out _, out var drain));
            Assert.That(drain!.Volume, Is.EqualTo(FixedPoint2.New(30)));
        });
    }
}
