#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Tests.Atmos;
using Content.Server.Atmos.EntitySystems;
using Content.Server.NPC.HTN;
using Content.Server.Radiation.Components;
using Content.Shared._Starlight.Genetics;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Mood;
using Content.Shared.Atmos;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Emp;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Systems;
using Content.Shared.Radiation.Components;
using Content.Shared.Stacks;
using Content.Shared.Temperature.Components;
using Content.Shared.Tests;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Starlight.Genetics;

[TestFixture]
public sealed class EngineerTraitTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true };

    private EntityUid _slime;
    private EntityCoordinates _coords;

    private async Task Setup(float mood, params (string Trait, float Strength)[] traits)
    {
        var map = await Pair.CreateTestMap();
        _coords = map.GridCoords;
        await Server.WaitPost(() =>
        {
            var ent = Server.EntMan;
            _slime = ent.SpawnAtPosition("GeneticSlime", _coords);
            ent.RemoveComponent<HTNComponent>(_slime);
            ent.RemoveComponent<TemperatureDamageComponent>(_slime); // The test map has no air, so it is freezing.
            SetTraits(_slime, traits);
            ent.System<MoodSystem>().SetValue(_slime, mood);
        });
    }

    private void SetTraits(EntityUid uid, params (string Trait, float Strength)[] traits)
    {
        var ent = Server.EntMan;
        var dict = new TraitDict();
        foreach (var (trait, strength) in traits)
            dict.Traits[trait] = FixedPoint2.New(strength);

        var genes = ent.GetComponent<GenesComponent>(uid);
        ent.System<GenesSystem>().SetGenes((uid, genes), [ent.System<IndividualGeneSystem>().CreateGene(null, null, null, dict)]);
        ent.System<GenesSystem>().UpdateTraits((uid, genes));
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

    private int CountPrototype(string id) =>
        Server.EntMan.AllEntities<MetaDataComponent>().Count(e => e.Comp.EntityPrototype?.ID == id);

    private FixedPoint2 Damage(string type) =>
        Server.EntMan.System<DamageableSystem>().GetAllDamage(_slime).DamageDict.GetValueOrDefault(type);

    private void Hurt(string type, float amount, bool ignoreResistances = false)
    {
        var damage = new DamageSpecifier();
        damage.DamageDict[type] = FixedPoint2.New(amount);
        Server.EntMan.System<DamageableSystem>().TryChangeDamage(_slime, damage, ignoreResistances);
    }

    [TestCase("EngineerHappySteel", "Steel", 2f, 60f, 10)]
    [TestCase("EngineerHappyGlass", "Glass", 3.9f, 60f, 10)]
    [TestCase("EngineerHappyPlasteel", "Plasteel", 4f, 60f, 20)]
    [TestCase("EngineerHappyPlasma", "Plasma", 9f, 60f, 40)]
    [TestCase("EngineerHappySteel", "Steel", 4f, 0f, 0)]
    public async Task HappySlimesMakeSheets(string trait, string stack, float strength, float mood, int expected)
    {
        await Setup(mood, (trait, strength));
        await Trigger();
        await Server.WaitAssertion(() =>
        {
            var stacks = Server.EntMan.AllEntities<StackComponent>().Where(s => s.Comp.StackTypeId == stack).Select(s => s.Comp.Count);
            Assert.That(stacks.Sum(), Is.EqualTo(expected));
        });
    }

    [TestCase(-80f, true)]
    [TestCase(0f, false)]
    public async Task OnlyAgitatedSlimesMakeEmps(float mood, bool expected)
    {
        await Setup(mood, ("EngineerAgitatedEmp", 2f));
        EntityUid near = default, far = default;
        await Server.WaitPost(() =>
        {
            near = Server.EntMan.SpawnAtPosition("APCBasic", _coords.Offset(new Vector2(1f, 0f)));
            far = Server.EntMan.SpawnAtPosition("APCBasic", _coords.Offset(new Vector2(4f, 0f)));
        });
        await Trigger();
        await Server.WaitAssertion(() =>
        {
            Assert.That(CountPrototype("EffectEmpPulse"), Is.EqualTo(expected ? 1 : 0));
            Assert.That(Server.EntMan.HasComponent<EmpDisabledComponent>(near), Is.EqualTo(expected));
            Assert.That(Server.EntMan.HasComponent<EmpDisabledComponent>(far), Is.False);
        });
    }

    /// <summary>
    /// The radiation follows the mood, also hits the slime itself, and stops when the slime can no longer be happy.
    /// </summary>
    [Test]
    public async Task OnlySatisfiedSlimesAreRadioactive()
    {
        await Setup(0f, ("EngineerRadioactive", 5f));
        var ent = Server.EntMan;
        RadiationSourceComponent source = default!;
        await Pair.RunSeconds(2.5f);
        await Server.WaitAssertion(() =>
        {
            source = ent.GetComponent<RadiationSourceComponent>(_slime);
            Assert.That(source.Intensity, Is.Zero);
            Assert.That(Damage("Radiation"), Is.EqualTo(FixedPoint2.Zero));
            ent.System<MoodSystem>().SetValue(_slime, 80f);
        });

        await Pair.RunSeconds(2.5f);
        await Server.WaitAssertion(() =>
        {
            var rtg = ent.SpawnEntity("GeneratorRTGDamaged", MapCoordinates.Nullspace);
            var expected = ent.GetComponent<RadiationSourceComponent>(rtg);
            Assert.That(source.Intensity, Is.EqualTo(expected.Intensity).Within(0.001f));
            Assert.That(source.Slope, Is.EqualTo(expected.Slope));
            ent.DeleteEntity(rtg);
            Assert.That(Damage("Radiation"), Is.GreaterThan(FixedPoint2.Zero));
            Hurt("Slash", 120f); // Enough to put it in crit
        });

        await Pair.RunSeconds(1.5f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(ent.System<MobStateSystem>().IsCritical(_slime));
            Assert.That(source.Intensity, Is.Zero);
            SetTraits(_slime, ("EngineerRadioactive", 2.9f));
            Assert.That(ent.HasComponent<RadiationSourceComponent>(_slime), Is.False);
            Assert.That(ent.HasComponent<TraitRadioactiveComponent>(_slime), Is.False);
        });
    }

    [Test]
    public async Task RadiationImmunity()
    {
        await Setup(0f, ("EngineerRadiationImmunity", 1f));
        await Server.WaitAssertion(() =>
        {
            Hurt("Radiation", 10f);
            Hurt("Slash", 10f);
            Assert.That(Damage("Radiation"), Is.EqualTo(FixedPoint2.Zero));
            Assert.That(Damage("Slash"), Is.EqualTo(FixedPoint2.New(10)));

            // Damage from before it was immune can still be healed.
            Hurt("Radiation", 10f, true);
            Hurt("Radiation", -4f);
            Assert.That(Damage("Radiation"), Is.EqualTo(FixedPoint2.New(6)));

            SetTraits(_slime);
            Assert.That(Server.EntMan.HasComponent<TraitRadiationImmunityComponent>(_slime), Is.False);
            Hurt("Radiation", 10f);
            Assert.That(Damage("Radiation"), Is.EqualTo(FixedPoint2.New(16)));
        });
    }

    /// <summary>
    /// Uses an actual source of radiation, and waits for it to reach the slime.
    /// </summary>
    [TestCase(true, 1f)]
    [TestCase(true, 5f)]
    [TestCase(false, 5f)]
    public async Task RadiationAffectsMoodAndHealth(bool irradiated, float strength)
    {
        await Setup(0f, ("EngineerEnjoysRadiation", strength), ("EngineerNeedsRadiation", strength), ("EngineerRadiationImmunity", 1f));
        await Server.WaitPost(() =>
        {
            if (irradiated)
                Server.EntMan.SpawnAtPosition("GeneratorRTGDamaged", _coords);
            Hurt("Slash", 30f);
            Server.EntMan.GetComponent<TraitAtmosReactionComponent>(_slime).NextUpdate = Server.Timing.CurTime + TimeSpan.FromSeconds(3);
        });
        await Pair.RunSeconds(4);

        await Server.WaitAssertion(() =>
        {
            var sign = irradiated ? 1f : -1f;
            var rads = Server.EntMan.GetComponent<RadiationReceiverComponent>(_slime).CurrentRadiation;
            Assert.That(rads, irradiated ? Is.GreaterThan(1f) : Is.Zero);
            Assert.That(Damage("Radiation"), Is.EqualTo(FixedPoint2.Zero));
            // One update is worth 5 seconds.
            Assert.That(Server.EntMan.System<DamageableSystem>().GetTotalDamage(_slime).Float(), Is.EqualTo(30f - (sign * strength)).Within(0.05f));
            Assert.That(Server.EntMan.System<MoodSystem>().GetValue(_slime), Is.EqualTo(sign * 2.5f * strength).Within(0.5f));
        });
    }

    /// <summary>
    /// Without immunity, a high enough strength heals more than the radiation hurts.
    /// </summary>
    [TestCase(1f, false)]
    [TestCase(15f, true)]
    public async Task NeedingRadiationCanOutpaceDamage(float strength, bool heals)
    {
        await Setup(0f, ("EngineerNeedsRadiation", strength));
        await Server.WaitPost(() =>
        {
            Server.EntMan.SpawnAtPosition("GeneratorRTGDamaged", _coords);
            Hurt("Slash", 50f);
        });
        await Pair.RunSeconds(11);
        await Server.WaitAssertion(() => Assert.That(
            Server.EntMan.System<DamageableSystem>().GetTotalDamage(_slime).Float(), heals ? Is.LessThan(50f) : Is.GreaterThan(50f)));
    }
}

[TestFixture]
public sealed class EngineerGasTest : AtmosTest
{
    protected override ResPath? TestMapPath => new("Maps/Test/Atmospherics/tile_atmosphere_test_room.yml");

    private EntityUid _slime;

    private async Task Setup(bool air, float mood, params (string Trait, float Strength)[] traits) => await Server.WaitAssertion(() =>
    {
        Assert.That(GetMarker(SEntMan.AllEntities<TestMarkerComponent>(), "source", out var source));
        if (air)
        {
            foreach (var tile in RelevantAtmos.Comp.Tiles.Values)
            {
                if (tile.Air is not { Immutable: false } mixture) continue;
                mixture.Temperature = Atmospherics.T20C;
                mixture.SetMoles(Gas.Nitrogen, Atmospherics.MolesCellStandard);
            }
        }

        _slime = SEntMan.SpawnAtPosition("GeneticSlime", SEntMan.GetComponent<TransformComponent>(source).Coordinates);
        SEntMan.RemoveComponent<HTNComponent>(_slime);
        // Without these, the slime would die, and its body heat would warm up the room.
        SEntMan.RemoveComponent<TemperatureDamageComponent>(_slime);
        SEntMan.RemoveComponent<TemperatureComponent>(_slime);

        SetTraits(traits);
        SEntMan.System<MoodSystem>().SetValue(_slime, mood);
    });

    private void SetTraits(params (string Trait, float Strength)[] traits)
    {
        var dict = new TraitDict();
        foreach (var (trait, strength) in traits)
            dict.Traits[trait] = FixedPoint2.New(strength);
        var genes = SEntMan.GetComponent<GenesComponent>(_slime);
        SEntMan.System<GenesSystem>().SetGenes((_slime, genes), [SEntMan.System<IndividualGeneSystem>().CreateGene(null, null, null, dict)]);
        SEntMan.System<GenesSystem>().UpdateTraits((_slime, genes));
    }

    private float TotalMoles(Gas gas) => RelevantAtmos.Comp.Tiles.Values.Sum(t => t.Air?.GetMoles(gas) ?? 0f);

    /// <summary>
    /// The heat in the room compared to room temperature, as the sum over all tiles in kelvin.
    /// </summary>
    private float Heating() => RelevantAtmos.Comp.Tiles.Values
        .Where(t => t.Air is { Immutable: false, TotalMoles: > 1f })
        .Sum(t => (t.Air!.Temperature - Atmospherics.T20C) * t.Air.TotalMoles / Atmospherics.MolesCellStandard);

    [TestCase("EngineerOxygen", Gas.Oxygen, 1f, 100f)]
    [TestCase("EngineerNitrogen", Gas.Nitrogen, 2.5f, 250f)]
    [TestCase("EngineerCarbonDioxide", Gas.CarbonDioxide, 1f, 100f)]
    [TestCase("EngineerPlasma", Gas.Plasma, 2f, 20f)]
    [TestCase("EngineerTritium", Gas.Tritium, 3f, 30f)]
    public async Task SatisfiedSlimesMakeGas(string trait, Gas gas, float strength, float expected)
    {
        await Setup(false, 80f, (trait, strength));
        await Pair.RunSeconds(9);
        await Server.WaitAssertion(() => Assert.That(TotalMoles(gas), Is.Zero));
        await Pair.RunSeconds(2);
        await Server.WaitAssertion(() => Assert.That(TotalMoles(gas), Is.EqualTo(expected).Within(expected * 0.02f)));
        await Pair.RunSeconds(10);
        await Server.WaitAssertion(() =>
        {
            Assert.That(TotalMoles(gas), Is.EqualTo(expected * 2f).Within(expected * 0.04f));
            Assert.That(SEntMan.EntityExists(_slime));
        });
    }

    [TestCase(1f, 10f)]
    [TestCase(3f, 30f)]
    public async Task SatisfiedSlimesHeatAir(float strength, float perSecond)
    {
        await Setup(true, 80f, ("EngineerHot", strength));
        await Pair.RunSeconds(3.5f);
        await Server.WaitAssertion(() => Assert.That(Heating(), Is.EqualTo(perSecond * 3f).Within(perSecond * 0.3f)));
    }

    /// <summary>
    /// Any strength multiplies the heat by 10000, which quickly reaches the highest temperature that gas can have.
    /// By itself, the trait does nothing.
    /// </summary>
    [TestCase(true, 3f)]
    [TestCase(true, 6f)]
    [TestCase(false, 3f)]
    public async Task SuperheatingMultipliesHeat(bool hot, float strength)
    {
        await Setup(true, 80f, hot ? [("EngineerHot", 1f), ("EngineerSuperheating", strength)] : [("EngineerSuperheating", strength)]);
        await Pair.RunSeconds(1.1f);
        await Server.WaitAssertion(() => Assert.That(Heating(), hot ? Is.EqualTo(100000f).Within(10000f) : Is.Zero.Within(1f)));
        await Pair.RunSeconds(4);
        await Server.WaitAssertion(() => Assert.That(
            RelevantAtmos.Comp.Tiles.Values.Max(t => t.Air?.Temperature ?? 0f), Is.LessThanOrEqualTo(Atmospherics.Tmax)));
    }

    [Test]
    public async Task UnsatisfiedSlimesDoNothing()
    {
        await Setup(true, 0f, ("EngineerHot", 5f), ("EngineerOxygen", 5f), ("EngineerNitrogen", 5f), ("EngineerCarbonDioxide", 5f),
            ("EngineerPlasma", 5f), ("EngineerTritium", 5f));
        var nitrogen = 0f;
        await Server.WaitPost(() => nitrogen = TotalMoles(Gas.Nitrogen));
        await Pair.RunSeconds(11);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Heating(), Is.Zero.Within(1f));
            Assert.That(TotalMoles(Gas.Nitrogen), Is.EqualTo(nitrogen).Within(1f));
            foreach (var gas in new[] { Gas.Oxygen, Gas.CarbonDioxide, Gas.Plasma, Gas.Tritium })
                Assert.That(TotalMoles(gas), Is.Zero, gas.ToString());
        });
    }

    /// <summary>
    /// Slimes that superheat the room while on fire are only hurt without the trait.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task HeatImmunity(bool immune)
    {
        (string, float)[] hot = [("EngineerHot", 1f), ("EngineerSuperheating", 3f)];
        (string, float)[] immunity = immune ? [("EngineerHeatImmunity", 1f)] : [];
        await Setup(true, 80f);
        await Server.WaitPost(() =>
        {
            foreach (var tile in RelevantAtmos.Comp.Tiles.Values)
            {
                if (tile.Air is { Immutable: false } air)
                    air.SetMoles(Gas.Oxygen, Atmospherics.OxygenMolesStandard);
            }

            // This one has to feel the temperature, unlike in the other tests.
            var coords = SEntMan.GetComponent<TransformComponent>(_slime).Coordinates;
            SEntMan.DeleteEntity(_slime);
            _slime = SEntMan.SpawnAtPosition("GeneticSlime", coords);
            SEntMan.RemoveComponent<HTNComponent>(_slime);
            SetTraits([.. hot, .. immunity]);
            SEntMan.System<MoodSystem>().SetValue(_slime, 80f);
        });
        // The client cannot handle entities that are already on fire when it first sees them.
        await Pair.RunTicksSync(5);
        await Server.WaitPost(() => SEntMan.System<FlammableSystem>().SetFireStacks(_slime, 5f, ignite: true));
        await Pair.RunSeconds(8);

        float Damage(string type) => SEntMan.System<DamageableSystem>().GetAllDamage(_slime).DamageDict.GetValueOrDefault(type).Float();
        await Server.WaitAssertion(() =>
        {
            Assert.That(RelevantAtmos.Comp.Tiles.Values.Max(t => t.Air?.Temperature ?? 0f), Is.GreaterThan(5000f));
            Assert.That(Damage("Heat"), immune ? Is.Zero : Is.GreaterThan(0f));
            Assert.That(Damage("Cold"), Is.Zero);
            if (!immune) return;

            Assert.That(SEntMan.GetComponent<TemperatureComponent>(_slime).CurrentTemperature, Is.LessThan(325f));

            // Weapons still work.
            var laser = new DamageSpecifier();
            laser.DamageDict["Heat"] = FixedPoint2.New(5);
            SEntMan.System<DamageableSystem>().TryChangeDamage(_slime, laser);
            Assert.That(Damage("Heat"), Is.EqualTo(5f));

            SetTraits();
            Assert.That(SEntMan.HasComponent<TraitHeatImmunityComponent>(_slime), Is.False);
        });
    }
}
