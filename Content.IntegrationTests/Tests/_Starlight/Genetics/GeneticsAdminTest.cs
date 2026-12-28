#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client._Starlight.Genetics.UI.Admin;
using Content.IntegrationTests.Fixtures;
using Content.Server.Administration.Managers;
using Content.Server.EUI;
using Content.Shared._Starlight.Genetics;
using Content.Shared._Starlight.Genetics.Admin;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Prototypes;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;
using Content.Shared.FixedPoint;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Server.Player;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using ServerEui = Content.Server._Starlight.Genetics.Admin.GeneticsAdminEui;

namespace Content.IntegrationTests.Tests._Starlight.Genetics;

[TestFixture]
public sealed class GeneticsAdminTest : GameTest
{
    private const string Trait = TestGenes.SteelTrait;
    private const string Sample = TestGenes.Steel;

    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true };

    private static TraitDict Traits(float strength) =>
        new(new Dictionary<ProtoId<GeneticTraitPrototype>, FixedPoint2> { [Trait] = strength });

    private async Task<ServerEui> OpenEui(EntityUid? target = null)
    {
        ServerEui eui = default!;
        await Server.WaitPost(() =>
        {
            var session = Server.ResolveDependency<IPlayerManager>().Sessions.Single();
            Server.ResolveDependency<IAdminManager>().PromoteHost(session);
            eui = new ServerEui(target);
            Server.ResolveDependency<EuiManager>().OpenEui(eui, session);
        });
        await Pair.RunTicksSync(5);
        return eui;
    }

    /// <summary>
    /// Changing a gene updates the entities that have it, but not the prototype it was made from.
    /// </summary>
    [Test]
    public async Task ModifyingGeneUpdatesUsesOnly()
    {
        var map = await Pair.CreateTestMap();
        var eui = await OpenEui();
        await Server.WaitAssertion(() =>
        {
            var ent = Server.EntMan;
            var genes = ent.System<GenesSystem>();
            var slime = ent.SpawnAtPosition("GeneticSlime", map.GridCoords);
            var comp = ent.GetComponent<GenesComponent>(slime);
            var gene = ent.System<IndividualGeneSystem>().GeneFromSample(Sample)!.Value;
            genes.SetGenes((slime, comp), [gene]);
            genes.UpdateTraits((slime, comp));
            Assert.That(ent.HasComponent<TraitPeriodicItemSpawnerComponent>(slime));

            var original = Server.ProtoMan.Index<SampleGenePrototype>(Sample).Traits.Traits[Trait];
            var net = ent.GetNetEntity(gene);

            eui.HandleMessage(new GeneticsAdminSaveGeneMessage(net, null, "Weak", null, Traits(0.5f)));
            Assert.That(gene.Comp.Traits.Traits[Trait], Is.EqualTo(FixedPoint2.New(0.5f)));
            Assert.That(ent.HasComponent<TraitPeriodicItemSpawnerComponent>(slime), Is.False);

            eui.HandleMessage(new GeneticsAdminSaveGeneMessage(net, null, "Strong", null, Traits(4f)));
            var spawner = ent.GetComponent<TraitPeriodicItemSpawnerComponent>(slime);
            Assert.That(spawner.SpawnCollectionInstances.Values.Single().Multiplier, Is.EqualTo(4));
            Assert.That(gene.Comp.Name, Is.EqualTo("Strong"));

            // Rejected as a whole.
            eui.HandleMessage(new GeneticsAdminSaveGeneMessage(net, null, "Bad", null, Traits(1000f)));
            eui.HandleMessage(new GeneticsAdminSaveGeneMessage(net, null, "Bad", "XYZ", Traits(1f)));
            Assert.That(gene.Comp.Name, Is.EqualTo("Strong"));

            Assert.That(Server.ProtoMan.Index<SampleGenePrototype>(Sample).Traits.Traits[Trait], Is.EqualTo(original));
        });
    }

    /// <summary>
    /// Created genes survive without a use until unpinned, and technical names cannot be reused.
    /// </summary>
    [Test]
    public async Task CreatedGenesArePinned()
    {
        var eui = await OpenEui();
        EntityUid gene = default;
        await Server.WaitAssertion(() =>
        {
            var ent = Server.EntMan;
            eui.HandleMessage(new GeneticsAdminSaveGeneMessage(null, "TEST1", null, "ACTG", Traits(2f)));
            eui.HandleMessage(new GeneticsAdminSaveGeneMessage(null, "TEST1", null, null, Traits(2f)));
            eui.HandleMessage(new GeneticsAdminSaveGeneMessage(null, TestGenes.SteelTechnicalName, null, null, Traits(2f))); // used by the sample gene

            var created = ent.AllEntities<IndividualGeneComponent>().Where(g => g.Comp.Pinned).ToList();
            Assert.That(created, Has.Count.EqualTo(1));
            Assert.That(created[0].Comp.Sequence, Is.EqualTo("ACTG"));
            gene = created[0];
            ent.System<IndividualGeneSystem>().ScheduleCleanup(gene);
        });

        await Server.WaitRunTicks(Server.Timing.TickRate * 21);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.EntMan.EntityExists(gene));
            eui.HandleMessage(new GeneticsAdminPinGeneMessage(Server.EntMan.GetNetEntity(gene), false));
        });

        await Server.WaitRunTicks(Server.Timing.TickRate * 21);
        await Server.WaitAssertion(() => Assert.That(Server.EntMan.EntityExists(gene), Is.False));
    }

    /// <summary>
    /// Adding and removing genes in the window only affects the entity once the set button is pressed.
    /// </summary>
    [Test]
    public async Task GenomeOnlyChangesWhenSet()
    {
        var map = await Pair.CreateTestMap();
        var ent = Server.EntMan;
        EntityUid slime = default;
        EntityUid added = default;
        await Server.WaitPost(() =>
        {
            slime = ent.SpawnAtPosition("GeneticSlime", map.GridCoords);
            added = ent.System<IndividualGeneSystem>().GeneFromSample(Sample)!.Value;
        });
        await OpenEui(slime);

        var tab = await GetTab<GenomeEditorTab>();
        await Click(tab, "genetics-admin-remove"); // the only gene in the genome
        await Click(tab, "genetics-admin-add", TestGenes.SteelTechnicalName);

        var genes = ent.GetComponent<GenesComponent>(slime).Genes;
        Assert.That(genes, Does.Not.Contain(added));
        Assert.That(genes, Has.Count.EqualTo(1));

        await Click(tab, "genetics-admin-set-genome");

        Assert.That(genes, Is.EquivalentTo(new[] { added }));
        Assert.That(ent.HasComponent<TraitPeriodicItemSpawnerComponent>(slime));
    }

    /// <summary>
    /// A gene can be made from scratch in the window.
    /// </summary>
    [Test]
    public async Task CreateGeneInWindow()
    {
        await OpenEui();
        var tab = await GetTab<GeneEditorTab>();
        await Click(tab, "genetics-admin-new");
        await Click(tab, "genetics-admin-add-trait");
        await Client.WaitPost(() => Descendants(tab).OfType<FloatSpinBox>().Single().Value = 7.25f);
        await Click(tab, "genetics-admin-create");

        var gene = Server.EntMan.AllEntities<IndividualGeneComponent>().Single(g => g.Comp.Pinned);
        Assert.That(gene.Comp.Traits.Traits.Values, Is.EqualTo(new[] { FixedPoint2.New(7.25f) }));

        // The window goes on to edit the gene that was created.
        await Client.WaitPost(() => Descendants(tab).OfType<FloatSpinBox>().Single().Value = 3f);
        await Click(tab, "genetics-admin-save");
        Assert.That(gene.Comp.Traits.Traits.Values, Is.EqualTo(new[] { FixedPoint2.New(3f) }));
        Assert.That(Server.EntMan.AllEntities<IndividualGeneComponent>().Count(g => g.Comp.Pinned), Is.EqualTo(1));
    }

    private async Task<T> GetTab<T>() where T : Control
    {
        T tab = default!;
        await Client.WaitAssertion(() =>
        {
            var ui = Client.ResolveDependency<IUserInterfaceManager>();
            var window = ui.WindowRoot.Children.OfType<GeneticsAdminWindow>().Single();
            tab = Descendants(window).OfType<T>().Single();
        });
        return tab;
    }

    /// <summary>
    /// Clicks the first button with the given text, optionally only one next to a label containing some text.
    /// </summary>
    private async Task Click(Control root, string locId, string? besideLabel = null)
    {
        Button button = default!;
        await Client.WaitAssertion(() =>
        {
            var text = Client.ResolveDependency<ILocalizationManager>().GetString(locId);
            button = Descendants(root).OfType<Button>().First(b =>
                b.Text == text
                && (besideLabel is null || b.Parent!.Children.OfType<Label>().Any(l => l.Text!.Contains(besideLabel))));
        });

        foreach (var state in new[] { BoundKeyState.Down, BoundKeyState.Up })
        {
            var center = new ScreenCoordinates(button.GlobalPixelPosition + button.PixelSize / 2, button.Window?.Id ?? default);
            await Client.DoGuiEvent(button, new GUIBoundKeyEventArgs(
                EngineKeyFunctions.UIClick, state, center, default, Vector2.Zero, Vector2.Zero));
            await Pair.RunTicksSync(1);
        }

        await Pair.RunTicksSync(5);
    }

    private static IEnumerable<Control> Descendants(Control root) =>
        root.Children.SelectMany(child => Descendants(child).Prepend(child));
}
