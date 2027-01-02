#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared._Starlight.Genetics;
using Content.Shared._Starlight.Genetics.Components;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Starlight.Genetics;

[TestFixture]
public sealed class GeneticsTest : GameTest
{
    /// <summary>
    /// The console identifies genes by technical name, so genes made in the same tick must not share one.
    /// </summary>
    [Test]
    public async Task GenesFromSameTickHaveUniqueNames()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var ent = Server.EntMan;
            var geneSystem = ent.System<IndividualGeneSystem>();
            var names = new List<string>();
            for (var i = 0; i < 20; i++)
            {
                var slime = ent.SpawnEntity("GeneticSlime", map.GridCoords);
                var gene = geneSystem.GenerateGeneFromEntity((slime, ent.GetComponent<GenesComponent>(slime)));
                names.Add(gene.Comp.TechnicalName);
            }

            Assert.That(names, Is.Unique);
        });
    }

    /// <summary>
    /// Starter genes are shared by everything that spawns with them, and get created again if they were deleted.
    /// </summary>
    [Test]
    public async Task StarterGenesAreShared()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var ent = Server.EntMan;
            var holders = new List<EntityUid>();

            EntityUid StarterGene()
            {
                var slime = ent.SpawnAtPosition("GeneticSlime", map.GridCoords);
                holders.Add(slime);
                return ent.GetComponent<GenesComponent>(slime).Genes.Single();
            }

            var gene = StarterGene();
            Assert.That(StarterGene(), Is.EqualTo(gene));

            var console = ent.SpawnAtPosition("ComputerGenetics", map.GridCoords);
            Assert.That(ent.GetComponent<GeneticsConsoleComponent>(console).AllGenes, Does.Contain(gene));
            holders.Add(console);

            foreach (var holder in holders)
                ent.DeleteEntity(holder);
            ent.QueueDeleteEntity(gene);
            Assert.That(StarterGene(), Is.Not.EqualTo(gene));
        });
    }

    /// <summary>
    /// Spawns missed while incapacitated are dropped, not made up for all at once.
    /// </summary>
    [Test]
    public async Task RevivedSlimeDoesNotCatchUpOnSpawns()
    {
        var map = await Pair.CreateTestMap();
        var ent = Server.EntMan;
        var timing = Server.ResolveDependency<IGameTiming>();
        EntityUid slime = default;
        TraitPeriodicItemSpawnerComponent spawner = default!;
        TimeSpan overdue = default;

        await Server.WaitAssertion(() =>
        {
            var genes = ent.System<GenesSystem>();
            slime = ent.SpawnEntity("GeneticSlime", map.GridCoords);
            var gene = ent.System<IndividualGeneSystem>().GeneFromSample(TestGenes.Steel);
            Assert.That(gene, Is.Not.Null);
            var comp = ent.GetComponent<GenesComponent>(slime);
            genes.InsertGene((slime, comp), gene!.Value);
            genes.UpdateTraits((slime, comp));
            spawner = ent.GetComponent<TraitPeriodicItemSpawnerComponent>(slime);

            ent.System<MobStateSystem>().ChangeMobState(slime, MobState.Dead);
            overdue = timing.CurTime - TimeSpan.FromMinutes(5);
            foreach (var key in spawner.WhenNextSpawns.Keys.ToList())
                spawner.WhenNextSpawns[key] = overdue;
        });

        await Server.WaitRunTicks(3);

        await Server.WaitAssertion(() =>
        {
            Assert.That(spawner.WhenNextSpawns.Values, Is.Not.Empty);
            Assert.That(spawner.WhenNextSpawns.Values, Is.All.EqualTo(overdue));
            ent.System<MobStateSystem>().ChangeMobState(slime, MobState.Alive);
        });

        await Server.WaitRunTicks(2);

        await Server.WaitAssertion(() =>
            Assert.That(spawner.WhenNextSpawns.Values, Is.All.GreaterThan(timing.CurTime)));
    }

    /// <summary>
    /// The console must not trust the contents of UI messages.
    /// </summary>
    [Test]
    public async Task ConsoleValidatesMessages()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var ent = Server.EntMan;
            var console = ent.SpawnEntity("ComputerGenetics", map.GridCoords);
            var comp = ent.GetComponent<GeneticsConsoleComponent>(console);
            var foreign = ent.System<IndividualGeneSystem>().CreateGene(null, "Foreign", null, new TraitDict());
            var own = comp.AllGenes.First();
            var foreignName = foreign.Comp.Name;

            void Send(BoundUserInterfaceMessage msg)
            {
                msg.Actor = console;
                ent.EventBus.RaiseLocalEvent(console, (object) msg);
            }

            Send(new GeneticsConsoleRenameGeneMessage(ent.GetNetEntity(foreign.Owner), "Hacked"));
            Assert.That(foreign.Comp.Name, Is.EqualTo(foreignName));

            Send(new GeneticsConsoleRenameGeneMessage(ent.GetNetEntity(own), " Renamed "));
            Send(new GeneticsConsoleRenameGeneMessage(ent.GetNetEntity(own), "  "));
            Assert.That(ent.GetComponent<IndividualGeneComponent>(own).Name, Is.EqualTo("Renamed"));

            Send(new GeneticsConsoleSetSortIndex(0, 2));
            Send(new GeneticsConsoleSetSortIndex(0, 99));
            Assert.That(comp.GenePoolSortIndex, Is.EqualTo(2));

            Send(new GeneticsConsoleDispenseSamplerMessage());
            Send(new GeneticsConsoleDispenseSamplerMessage());
            Assert.That(ent.Count<GeneSamplerComponent>(), Is.EqualTo(1));
        });
    }
}
