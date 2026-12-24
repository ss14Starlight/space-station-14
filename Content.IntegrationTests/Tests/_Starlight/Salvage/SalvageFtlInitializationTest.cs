using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Starlight.Shuttles.Systems;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared._Starlight.Shuttles;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._Starlight.Salvage;

[TestFixture]
[TestOf(typeof(SharedShuttleSystem))]
public sealed class SalvageFtlInitializationTest : GameTest
{
    [Test]
    public async Task UninitializedDestinationIsRejectedButInitializedPausedMapIsValid()
    {
        var server = Pair.Server;
        var entManager = server.EntMan;
        var mapSystem = entManager.System<SharedMapSystem>();
        var shuttleSystem = entManager.System<SharedShuttleSystem>();

        await server.WaitAssertion(() =>
        {
            var sourceMap = mapSystem.CreateMap(out _);
            var targetMap = mapSystem.CreateMap(out var targetMapId, runMapInit: false);
            var shuttle = entManager.SpawnEntity(null, new EntityCoordinates(sourceMap, default));
            entManager.AddComponent<FTLDestinationComponent>(targetMap);

            Assert.Multiple(() =>
            {
                Assert.That(mapSystem.IsInitialized(targetMapId), Is.False);
                Assert.That(shuttleSystem.CanFTLTo(shuttle, targetMapId, shuttle), Is.False);
            });

            mapSystem.SetPaused(targetMapId, false);

            Assert.That(mapSystem.IsPaused(targetMapId), Is.True);

            mapSystem.InitializeMap(targetMapId);
            mapSystem.SetPaused(targetMapId, true);

            Assert.Multiple(() =>
            {
                Assert.That(mapSystem.IsInitialized(targetMapId), Is.True);
                Assert.That(mapSystem.IsPaused(targetMapId), Is.True);
                Assert.That(shuttleSystem.CanFTLTo(shuttle, targetMapId, shuttle), Is.True);
            });

            mapSystem.SetPaused(targetMapId, false);

            Assert.That(mapSystem.IsPaused(targetMapId), Is.False);
        });
    }

    [Test]
    public async Task FTLExclusionCheckRejectsApproachesInsideEnabledZones()
    {
        var server = Pair.Server;
        var entManager = server.EntMan;
        var mapSystem = entManager.System<SharedMapSystem>();
        var consoleSystem = entManager.System<ShuttleConsoleSystem>();

        await server.WaitAssertion(() =>
        {
            var map = mapSystem.CreateMap(out _);
            var exclusionUid = entManager.SpawnEntity(null, new EntityCoordinates(map, Vector2.Zero));
            entManager.AddComponent<FTLExclusionComponent>(exclusionUid);

            var approach = new EntityCoordinates(map, new Vector2(9f, 0f));
            Assert.That(consoleSystem.IsFTLExclusionFree(approach), Is.False);

            var outside = new EntityCoordinates(map, new Vector2(50f, 0f));
            Assert.That(consoleSystem.IsFTLExclusionFree(outside), Is.True);
        });
    }

    [Test]
    public async Task EmptyStarMapLandingCanOnlyBeReservedByOneShuttle()
    {
        var server = Pair.Server;
        var entManager = server.EntMan;
        var mapSystem = entManager.System<SharedMapSystem>();
        var starMapSystem = entManager.System<StarMapCoordinateSystem>();

        await server.WaitAssertion(() =>
        {
            var emptyMap = starMapSystem.GetOrCreateEmptySpaceMap(new StarMapCoordinate(120f, -80f));
            var firstSourceMap = mapSystem.CreateMap(out _);
            var secondSourceMap = mapSystem.CreateMap(out _);
            var firstShuttle = entManager.SpawnAtPosition(null, new EntityCoordinates(firstSourceMap, Vector2.Zero));
            var secondShuttle = entManager.SpawnAtPosition(null, new EntityCoordinates(secondSourceMap, Vector2.Zero));

            Assert.That(starMapSystem.TryReserveEmptySpaceMapLanding(emptyMap, firstShuttle), Is.True);
            Assert.That(starMapSystem.IsEmptySpaceMapReservedForOther(emptyMap, secondShuttle), Is.True);
            Assert.That(starMapSystem.TryReserveEmptySpaceMapLanding(emptyMap, secondShuttle), Is.False);

            starMapSystem.ReleaseEmptySpaceMapLanding(emptyMap, firstShuttle);

            Assert.That(starMapSystem.TryReserveEmptySpaceMapLanding(emptyMap, secondShuttle), Is.True);
        });
    }
}
