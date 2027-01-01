#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Body.Components;
using Content.Shared._Starlight.Genetics;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;
using Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;
using Content.Shared._Starlight.Mood;
using Content.Shared.Atmos;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Temperature.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Starlight.Genetics;

[TestFixture]
public sealed class AtmosTraitTest : GameTest
{
    private const float Tolerance = 0.5f;

    /// <summary>
    /// Creates a map, without any grid, that is filled with the given gases at room temperature.
    /// </summary>
    private MapCoordinates CreateAtmosphere(params (Gas Gas, float Moles)[] gases)
    {
        var mixture = new GasMixture(Atmospherics.CellVolume) { Temperature = Atmospherics.T20C };
        foreach (var (gas, moles) in gases)
            mixture.SetMoles(gas, moles);

        var map = Server.EntMan.System<SharedMapSystem>().CreateMap(out var mapId);
        Server.EntMan.System<AtmosphereSystem>().SetMapAtmosphere(map, false, mixture);
        return new MapCoordinates(0f, 0f, mapId);
    }

    /// <summary>
    /// Spawns a slime with only the given traits, without those it would normally start with.
    /// </summary>
    private EntityUid SpawnSlime(MapCoordinates coords, params (string Trait, float Strength)[] traits)
    {
        var ent = Server.EntMan;
        var slime = ent.SpawnEntity("GeneticSlime", coords);
        var comp = ent.GetComponent<GenesComponent>(slime);
        var dict = new TraitDict();
        foreach (var (trait, strength) in traits)
            dict.Traits[trait] = FixedPoint2.New(strength);

        ent.System<GenesSystem>().SetGenes((slime, comp), [ent.System<IndividualGeneSystem>().CreateGene(null, null, null, dict)]);
        ent.System<GenesSystem>().UpdateTraits((slime, comp));
        if (ent.TryGetComponent(slime, out TraitAtmosReactionComponent? reaction))
            reaction.NextUpdate = TimeSpan.Zero;
        return slime;
    }

    private void Hurt(EntityUid uid, float amount)
    {
        var damage = new DamageSpecifier();
        damage.DamageDict["Slash"] = FixedPoint2.New(amount);
        Server.EntMan.System<DamageableSystem>().TryChangeDamage(uid, damage, true);
    }

    private float Mood(EntityUid uid) => Server.EntMan.System<MoodSystem>().GetValue(uid);
    private float Damage(EntityUid uid) => Server.EntMan.System<DamageableSystem>().GetTotalDamage(uid).Float();

    [Test]
    public async Task GasTraitsScaleWithStrength()
    {
        EntityUid happy = default, happier = default, sad = default, sadder = default;
        EntityUid healed = default, healedMore = default, hurt = default, hurtMore = default;

        await Server.WaitPost(() =>
        {
            var plasma = CreateAtmosphere((Gas.Plasma, 5f), (Gas.Nitrogen, 80f));
            var trace = CreateAtmosphere((Gas.Plasma, 4.5f), (Gas.Nitrogen, 80f));

            happy = SpawnSlime(plasma, ("AtmosEnjoysPlasma", 1f));
            happier = SpawnSlime(plasma, ("AtmosEnjoysPlasma", 3f));
            sad = SpawnSlime(trace, ("AtmosEnjoysPlasma", 1f));
            sadder = SpawnSlime(trace, ("AtmosEnjoysPlasma", 3f));

            healed = SpawnSlime(plasma, ("AtmosNeedsPlasma", 1f));
            healedMore = SpawnSlime(plasma, ("AtmosNeedsPlasma", 3f));
            hurt = SpawnSlime(trace, ("AtmosNeedsPlasma", 1f));
            hurtMore = SpawnSlime(trace, ("AtmosNeedsPlasma", 3f));
            foreach (var slime in new[] { healed, healedMore, hurt, hurtMore })
                Hurt(slime, 20f);
        });
        await Server.WaitRunTicks(3);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(Mood(happy), Is.EqualTo(2.5f).Within(Tolerance));
                Assert.That(Mood(happier), Is.EqualTo(7.5f).Within(Tolerance));
                Assert.That(Mood(sad), Is.EqualTo(-2.5f).Within(Tolerance));
                Assert.That(Mood(sadder), Is.EqualTo(-7.5f).Within(Tolerance));
                Assert.That(Damage(happy), Is.Zero);
                Assert.That(Damage(sadder), Is.Zero);

                Assert.That(Damage(healed), Is.EqualTo(19f).Within(0.05f));
                Assert.That(Damage(healedMore), Is.EqualTo(17f).Within(0.05f));
                Assert.That(Damage(hurt), Is.EqualTo(21f).Within(0.05f));
                Assert.That(Damage(hurtMore), Is.EqualTo(23f).Within(0.05f));
                Assert.That(Mood(healed), Is.Zero);
                Assert.That(Mood(hurtMore), Is.Zero);
            });
        });
    }

    /// <summary>
    /// At any pressure, exactly one of the pressure traits is content.
    /// </summary>
    [TestCase(0f, "VeryLowPressure")]
    [TestCase(50f, "LowPressure")]
    [TestCase(Atmospherics.OneAtmosphere, "NormalPressure")]
    [TestCase(300f, "HighPressure")]
    [TestCase(2000f, "VeryHighPressure")]
    public async Task PressureTraitsConflict(float pressure, string expected)
    {
        string[] all = ["VeryLowPressure", "LowPressure", "NormalPressure", "HighPressure", "VeryHighPressure"];
        var slimes = new Dictionary<string, EntityUid>();
        EntityUid conflicted = default;

        await Server.WaitPost(() =>
        {
            var coords = CreateAtmosphere((Gas.Nitrogen, pressure / Atmospherics.OneAtmosphere * Atmospherics.MolesCellStandard));
            foreach (var id in all)
                slimes[id] = SpawnSlime(coords, ($"AtmosEnjoys{id}", 1f));
            conflicted = SpawnSlime(coords, all.Select(id => ($"AtmosEnjoys{id}", 1f)).ToArray());
        });
        await Server.WaitRunTicks(3);

        await Server.WaitAssertion(() =>
        {
            foreach (var (id, slime) in slimes)
                Assert.That(Mood(slime), Is.EqualTo(id == expected ? 2.5f : -2.5f).Within(Tolerance), id);
            Assert.That(Mood(conflicted), Is.EqualTo(-7.5f).Within(Tolerance));
        });
    }

    /// <summary>
    /// Without any traits for it, slimes do not care about air or pressure, but the cold still hurts.
    /// </summary>
    [Test]
    public async Task OnlyColdHurtsByDefault()
    {
        EntityUid warm = default, cold = default;
        await Server.WaitAssertion(() =>
        {
            var ent = Server.EntMan;
            var coords = CreateAtmosphere();
            warm = SpawnSlime(coords);
            cold = SpawnSlime(coords);
            Assert.That(ent.HasComponent<RespiratorComponent>(warm), Is.False);
            Assert.That(ent.HasComponent<BarotraumaComponent>(warm), Is.False);
            Assert.That(ent.HasComponent<TraitAtmosReactionComponent>(warm), Is.False);
            ent.RemoveComponent<TemperatureDamageComponent>(warm);

            // Space is cold.
            ent.System<AtmosphereSystem>().SetMapAtmosphere(ent.System<SharedMapSystem>().GetMap(coords.MapId), true, GasMixture.SpaceGas);
        });
        await Pair.RunSeconds(20);

        await Server.WaitAssertion(() =>
        {
            Assert.That(Damage(warm), Is.Zero);
            Assert.That(Damage(cold), Is.GreaterThan(0f));
        });
    }

    /// <summary>
    /// Heat immunity makes no difference in the cold.
    /// </summary>
    [Test]
    public async Task HeatImmunityDoesNotHelpAgainstCold()
    {
        EntityUid immune = default, normal = default;
        await Server.WaitPost(() =>
        {
            var ent = Server.EntMan;
            var coords = CreateAtmosphere();
            immune = SpawnSlime(coords, ("EngineerHeatImmunity", 5f));
            normal = SpawnSlime(new MapCoordinates(20f, 0f, coords.MapId));

            var cold = new GasMixture(Atmospherics.CellVolume) { Temperature = 50f };
            cold.SetMoles(Gas.Nitrogen, Atmospherics.MolesCellStandard);
            ent.System<AtmosphereSystem>().SetMapAtmosphere(ent.System<SharedMapSystem>().GetMap(coords.MapId), false, cold);
        });

        for (var i = 0; i < 12 && Damage(normal) <= 0f; i++)
            await Pair.RunSeconds(10);
        await Pair.RunSeconds(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(Damage(normal), Is.GreaterThan(0f));
            Assert.That(Damage(immune), Is.EqualTo(Damage(normal)).Within(0.1f * Damage(normal)));
        });
    }

    /// <summary>
    /// Every gas has a trait for mood and one for health, and slimes can get all of them.
    /// </summary>
    [Test]
    public async Task EveryGasHasTraits()
    {
        await Server.WaitAssertion(() =>
        {
            var proto = Server.ResolveDependency<IPrototypeManager>();
            var available = proto.Index<EntityPrototype>("GeneticSlime").Components["Genes"].Component as GenesComponent;
            var parts = available!.AvailableTraits
                .SelectMany(id => proto.Index<GeneticTraitPrototype>(id).Parts)
                .OfType<TraitAtmosReactionPart>()
                .ToList();

            foreach (var gas in Enum.GetValues<Gas>())
            {
                Assert.That(parts.Count(p => p.Gas == gas && p.Mood > 0f), Is.EqualTo(1), $"{gas} mood");
                Assert.That(parts.Count(p => p.Gas == gas && p.Healing > 0f && !p.Damage.Empty), Is.EqualTo(1), $"{gas} health");
            }

            Assert.That(parts.Count(p => p.Gas == null && !p.Radiation), Is.EqualTo(10));
        });
    }
}
