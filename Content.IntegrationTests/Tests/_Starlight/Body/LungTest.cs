using Content.IntegrationTests.Fixtures;
using Content.Server.Atmos.EntitySystems;
using Content.Server._Starlight.Medical.Body.Systems;
using Content.Server.Body.Components;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body.Components;
using Content.Shared.Atmos.Components;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using System.Numerics;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using Content.Shared._Starlight.Medical.Body.Systems;

namespace Content.IntegrationTests.Tests._Starlight.Body
{
    [TestFixture]
    [TestOf(typeof(LungSystem))]
    public sealed class LungTest : GameTest
    {
        [TestPrototypes]
        private const string Prototypes = @"
    -   type: entity
        name: HumanLungDummy
        id: HumanLungDummy
        components:
        -   type: SolutionManager
        -   type: Body
            prototype: Human
        -   type: MobState
            allowedStates:
                - Alive
        -   type: Damageable
        -   type: Injurable
        -   type: ThermalRegulator
            metabolismHeat: 5000
            radiatedHeat: 400
            implicitHeatRegulation: 5000
            sweatHeatRegulation: 5000
            shiveringHeatRegulation: 5000
            normalBodyTemperature: 310.15
            thermalRegulationTemperatureThreshold: 25
        -   type: Respirator
            damage:
                types:
                    Asphyxiation: 1.5
            damageRecovery:
                types:
                    Asphyxiation: -1.5
    ";

        [Test]
        public async Task AirConsistencyTest()
        {
            // --- Setup
            var pair = Pair;
            var server = pair.Server;

            await server.WaitIdleAsync();

            var entityManager = server.ResolveDependency<IEntityManager>();
            var mapLoader = entityManager.System<MapLoaderSystem>();
            var mapSys = entityManager.System<SharedMapSystem>();

            EntityUid? grid = null;
            BodyComponent body = default;
            RespiratorComponent resp = default;
            EntityUid human = default;
            GridAtmosphereComponent relevantAtmos = default;
            var startingMoles = 0.0f;

            var testMapName = new ResPath("Maps/Test/Breathing/3by3-20oxy-80nit.yml");

            await server.WaitPost(() =>
            {
                mapSys.CreateMap(out var mapId);
                Assert.That(mapLoader.TryLoadGrid(mapId, testMapName, out var gridEnt));
                grid = gridEnt!.Value.Owner;
            });

            Assert.That(grid, Is.Not.Null, $"Test blueprint {testMapName} not found.");

            float GetMapMoles()
            {
                var totalMapMoles = 0.0f;
                foreach (var tile in relevantAtmos.Tiles.Values)
                {
                    totalMapMoles += tile.Air?.TotalMoles ?? 0.0f;
                }

                return totalMapMoles;
            }

            await server.WaitAssertion(() =>
            {
                var center = new Vector2(0.5f, 0.5f);
                var coordinates = new EntityCoordinates(grid.Value, center);
                human = entityManager.SpawnEntity("HumanLungDummy", coordinates);
                relevantAtmos = entityManager.GetComponent<GridAtmosphereComponent>(grid.Value);
                startingMoles = 100f; // Hardcoded because GetMapMoles returns 900 here for some reason.

#pragma warning disable NUnit2045
                Assert.That(entityManager.TryGetComponent(human, out body), Is.True);
                Assert.That(entityManager.TryGetComponent(human, out resp), Is.True);
#pragma warning restore NUnit2045
            });

            // --- End setup

            var inhaleCycles = 20;
            for (var i = 0; i < inhaleCycles; i++)
            {
                // Breathe in
                await PoolManager.WaitUntil(server, () => resp.Status == RespiratorStatus.Exhaling);
                Assert.That(
                    GetMapMoles(), Is.LessThan(startingMoles),
                    "Did not inhale in any gas"
                );

                // Breathe out
                await PoolManager.WaitUntil(server, () => resp.Status == RespiratorStatus.Inhaling);
                Assert.That(
                    GetMapMoles(), Is.EqualTo(startingMoles).Within(0.0002),
                    "Did not exhale as much gas as was inhaled"
                );
            }
        }

        [Test]
        public async Task SleepingReducesGasIntakeWithoutChangingBreathingInterval()
        {
            var pair = Pair;
            var server = pair.Server;
            await server.WaitIdleAsync();

            var entityManager = server.ResolveDependency<IEntityManager>();
            var mapLoader = entityManager.System<MapLoaderSystem>();
            var mapSys = entityManager.System<SharedMapSystem>();
            EntityUid? grid = null;
            EntityUid human = default;
            GridAtmosphereComponent relevantAtmos = default;
            RespiratorComponent respirator = null!;
            var testMapName = new ResPath("Maps/Test/Breathing/3by3-20oxy-80nit.yml");

            await server.WaitPost(() =>
            {
                mapSys.CreateMap(out var mapId);
                Assert.That(mapLoader.TryLoadGrid(mapId, testMapName, out var gridEnt));
                grid = gridEnt!.Value.Owner;
            });

            Assert.That(grid, Is.Not.Null, $"Test blueprint {testMapName} not found.");

            float GetMapMoles()
            {
                var totalMapMoles = 0.0f;
                foreach (var tile in relevantAtmos.Tiles.Values)
                {
                    totalMapMoles += tile.Air?.TotalMoles ?? 0.0f;
                }

                return totalMapMoles;
            }

            await server.WaitAssertion(() =>
            {
                var coordinates = new EntityCoordinates(grid.Value, new Vector2(0.5f, 0.5f));
                human = entityManager.SpawnAttachedTo("HumanLungDummy", coordinates);
                relevantAtmos = entityManager.GetComponent<GridAtmosphereComponent>(grid.Value);
                respirator = entityManager.GetComponent<RespiratorComponent>(human);
            });

            try
            {
                await pair.RunSeconds(1);

                var awakeGasIntake = 0f;
                var sleepingGasIntake = 0f;
                var nextUpdateBeforeSleep = TimeSpan.Zero;
                var adjustedUpdateIntervalBeforeSleep = TimeSpan.Zero;
                await server.WaitAssertion(() =>
                {
                    var respiratorSystem = server.System<RespiratorSystem>();
                    var sleeping = server.System<SleepingSystem>();

                    var awakeMolesBefore = GetMapMoles();
                    respiratorSystem.Inhale((human, respirator));
                    awakeGasIntake = awakeMolesBefore - GetMapMoles();

                    nextUpdateBeforeSleep = respirator.NextUpdate;
                    adjustedUpdateIntervalBeforeSleep = respirator.AdjustedUpdateInterval;
                    using (Assert.EnterMultipleScope())
                    {
                        Assert.That(sleeping.TrySleeping(human), Is.True);
                        Assert.That(respirator.NextUpdate, Is.EqualTo(nextUpdateBeforeSleep));
                    }

                    var sleepingMolesBefore = GetMapMoles();
                    respiratorSystem.Inhale((human, respirator));
                    sleepingGasIntake = sleepingMolesBefore - GetMapMoles();
                });

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(awakeGasIntake, Is.GreaterThan(0f));
                    Assert.That(sleepingGasIntake,
                        Is.EqualTo(awakeGasIntake / 3f).Within(awakeGasIntake * 0.05f));
                }

                await PoolManager.WaitUntil(server, () => respirator.NextUpdate > nextUpdateBeforeSleep);
                await server.WaitAssertion(() =>
                {
                    var sleeping = server.System<SleepingSystem>();
                    var timing = server.ResolveDependency<IGameTiming>();

                    using (Assert.EnterMultipleScope())
                    {
                        Assert.That((respirator.NextUpdate - timing.CurTime).TotalSeconds,
                            Is.EqualTo(adjustedUpdateIntervalBeforeSleep.TotalSeconds).Within(0.1));
                        Assert.That(sleeping.TryWaking(human, force: true), Is.True);
                        Assert.That((respirator.NextUpdate - timing.CurTime).TotalSeconds,
                            Is.EqualTo(adjustedUpdateIntervalBeforeSleep.TotalSeconds).Within(0.1));
                    }
                });
            }
            finally
            {
                await server.WaitPost(() => entityManager.DeleteEntity(human));
                await pair.RunUntilSynced();
            }
        }

        [Test]
        public async Task NoSuffocationTest()
        {
            var pair = Pair;
            var server = pair.Server;

            var entityManager = server.ResolveDependency<IEntityManager>();
            var cfg = server.ResolveDependency<IConfigurationManager>();
            var mapLoader = entityManager.System<MapLoaderSystem>();
            var mapSys = entityManager.System<SharedMapSystem>();

            EntityUid? grid = null;
            RespiratorComponent respirator = null;
            EntityUid human = default;

            var testMapName = new ResPath("Maps/Test/Breathing/3by3-20oxy-80nit.yml");

            await server.WaitPost(() =>
            {
                mapSys.CreateMap(out var mapId);
                Assert.That(mapLoader.TryLoadGrid(mapId, testMapName, out var gridEnt));
                grid = gridEnt!.Value.Owner;
            });

            Assert.That(grid, Is.Not.Null, $"Test blueprint {testMapName} not found.");

            await server.WaitAssertion(() =>
            {
                var center = new Vector2(0.5f, 0.5f);

                var coordinates = new EntityCoordinates(grid.Value, center);
                human = entityManager.SpawnEntity("HumanLungDummy", coordinates);

                var mixture = entityManager.System<AtmosphereSystem>().GetContainingMixture(human);
#pragma warning disable NUnit2045
                Assert.That(mixture.TotalMoles, Is.GreaterThan(0));
                Assert.That(entityManager.HasComponent<BodyComponent>(human), Is.True);
                Assert.That(entityManager.TryGetComponent(human, out respirator), Is.True);
                Assert.That(respirator.SuffocationCycles, Is.LessThanOrEqualTo(respirator.SuffocationCycleThreshold));
#pragma warning restore NUnit2045
            });

            var increment = 10;

            // 20 seconds
            var total = 20 * cfg.GetCVar(CVars.NetTickrate);

            for (var tick = 0; tick < total; tick += increment)
            {
                await server.WaitRunTicks(increment);
                await server.WaitAssertion(() =>
                {
                    Assert.That(respirator.SuffocationCycles, Is.LessThanOrEqualTo(respirator.SuffocationCycleThreshold),
                        $"Entity {entityManager.GetComponent<MetaDataComponent>(human).EntityName} is suffocating on tick {tick}");
                });
            }
        }
    }
}
