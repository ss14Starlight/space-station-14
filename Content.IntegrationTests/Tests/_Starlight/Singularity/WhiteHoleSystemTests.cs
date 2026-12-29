using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server.Physics.Components;
using Content.Server._Starlight.Singularity.Components;
using Content.Server._Starlight.Singularity.EntitySystems;
using Content.Shared.CCVar;
using Content.Shared.Explosion.Components;
using Content.Shared._Starlight.Singularity.Components;
using Content.Shared.Singularity.Components;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Starlight.Singularity;

[TestFixture, TestOf(typeof(WhiteHoleSystem))]
public sealed class WhiteHoleSystemTests : GameTest
{
    private static readonly EntProtoId SingularityGeneratorPrototype = "SingularityGenerator";
    private static readonly EntProtoId EngineGeneratedSingularityPrototype = "SingularityEngineGenerated";

    [Test]
    public async Task SingularityAndWhiteHoleAreDeletedOnContact()
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();
        EntityUid singularity = default;

        await server.WaitAssertion(() =>
        {
            singularity = server.EntMan.Spawn("Singularity", new MapCoordinates(Vector2.Zero, map.MapId));
            Assert.That(server.EntMan.HasComponent<RandomWalkComponent>(singularity), Is.True);
        });

        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.Deleted(singularity), Is.True);

            var linkedWhiteHoleExists = false;
            var query = server.EntMan.EntityQueryEnumerator<WhiteHoleComponent>();
            while (query.MoveNext(out _, out var whiteHole))
            {
                if (whiteHole.LinkedSingularity == singularity)
                    linkedWhiteHoleExists = true;
            }

            Assert.That(linkedWhiteHoleExists, Is.False);

            var annihilationExplosionExists = false;
            var explosionQuery = server.EntMan.EntityQueryEnumerator<ExplosionVisualsComponent>();
            while (explosionQuery.MoveNext(out _, out var explosion))
            {
                if (explosion.ExplosionType == "MicroBomb")
                    annihilationExplosionExists = true;
            }

            Assert.That(annihilationExplosionExists, Is.True);
        });
    }

    [Test]
    public async Task GeneratorSingularitySpiralsAroundItsLocalWhiteHole()
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();
        var initialPosition = new Vector2(100f, 0f);
        EntityUid singularity = default;
        var orbitAnchor = Vector2.Zero;
        var initialOrbitRadius = 0f;
        var whiteHoleOrbitRadius = 0f;

        await server.WaitAssertion(() =>
        {
            singularity = server.EntMan.Spawn(
                "SingularityEngineGenerated",
                new MapCoordinates(initialPosition, map.MapId));
            var spiral = server.EntMan.GetComponent<SingularitySpiralComponent>(singularity);
            orbitAnchor = spiral.OrbitAnchor ?? Vector2.Zero;
            initialOrbitRadius = spiral.InitialOrbitRadius ?? 0f;
            whiteHoleOrbitRadius = spiral.WhiteHoleOrbitRadius;
        });

        await Pair.RunTicksSync(30);

        var position = Vector2.Zero;
        var whiteHolePosition = Vector2.Zero;
        var hasRandomWalk = false;
        var hasLinkedWhiteHole = false;
        await server.WaitAssertion(() =>
        {
            hasRandomWalk = server.EntMan.HasComponent<RandomWalkComponent>(singularity);
            if (server.EntMan.TryGetComponent<SingularitySpiralComponent>(singularity, out var spiral)
                && spiral.InitialOrbitRadius is { } radius)
            {
                initialOrbitRadius = radius;
                orbitAnchor = spiral.OrbitAnchor ?? orbitAnchor;
            }

            position = server.System<SharedTransformSystem>().GetMapCoordinates(singularity).Position;
            var query = server.EntMan.EntityQueryEnumerator<WhiteHoleComponent>();
            while (query.MoveNext(out var uid, out var component))
            {
                if (component.LinkedSingularity == singularity)
                {
                    whiteHolePosition = server.System<SharedTransformSystem>().GetMapCoordinates(uid).Position;
                    hasLinkedWhiteHole = true;
                    break;
                }
            }
        });

        Assert.That(hasRandomWalk, Is.False);
        Assert.That(hasLinkedWhiteHole, Is.True);
        var currentOffset = position - orbitAnchor;
        var expectedWhiteHolePosition = orbitAnchor - currentOffset * (whiteHoleOrbitRadius / initialOrbitRadius);
        Assert.That(currentOffset.Length(), Is.LessThan(initialOrbitRadius));
        Assert.That(MathF.Abs(currentOffset.Y), Is.GreaterThan(0f));
        Assert.That(Vector2.Distance(whiteHolePosition, expectedWhiteHolePosition), Is.LessThan(0.001f));
    }

    [Test]
    public async Task AnnihilationIntensityIsThirtyPercentAboveTheGasTankExplosionCap()
    {
        var server = Pair.Server;

        await server.WaitAssertion(() =>
        {
            var whiteHole = server.System<WhiteHoleSystem>();
            var config = server.ResolveDependency<IConfigurationManager>();
            const float maxExplosionIntensity = 18f;
            const float boostedExplosionIntensity = maxExplosionIntensity * 1.3f;
            var previousMaxExplosionIntensity = config.GetCVar(CCVars.AtmosTankFragment);
            try
            {
                config.SetCVar(CCVars.AtmosTankFragment, maxExplosionIntensity);

                Assert.That(
                    whiteHole.GetAnnihilationIntensity(1),
                    Is.EqualTo(boostedExplosionIntensity / 3f).Within(0.001f));
                Assert.That(
                    whiteHole.GetAnnihilationIntensity(2),
                    Is.EqualTo(boostedExplosionIntensity * 2f / 3f).Within(0.001f));
                Assert.That(
                    whiteHole.GetAnnihilationIntensity(3),
                    Is.EqualTo(boostedExplosionIntensity).Within(0.001f));
                Assert.That(
                    whiteHole.GetAnnihilationIntensity(6),
                    Is.EqualTo(boostedExplosionIntensity).Within(0.001f));
            }
            finally
            {
                config.SetCVar(CCVars.AtmosTankFragment, previousMaxExplosionIntensity);
            }
        });
    }

    [Test]
    public async Task SingularityGeneratorDefaultsToTheLocalOrbitPrototype()
    {
        var server = Pair.Server;

        await server.WaitAssertion(() =>
        {
            var prototypeManager = server.ResolveDependency<IPrototypeManager>();
            var prototype = prototypeManager.Index<EntityPrototype>(SingularityGeneratorPrototype.Id);
            var engineSingularity =
                prototypeManager.Index<EntityPrototype>(EngineGeneratedSingularityPrototype.Id);

            Assert.That(
                prototype.TryComp<SingularityGeneratorComponent>(
                    out var generator,
                    server.EntMan.ComponentFactory),
                Is.True);
            Assert.That(generator.SpawnPrototype?.Id, Is.EqualTo(EngineGeneratedSingularityPrototype.Id));
            Assert.That(engineSingularity.HideSpawnMenu, Is.False);
            Assert.That(engineSingularity.EditorSuffix, Is.EqualTo("Engine"));
        });
    }
}
