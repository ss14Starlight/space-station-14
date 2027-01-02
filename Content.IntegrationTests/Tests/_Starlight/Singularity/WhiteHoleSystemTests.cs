using System.Collections.Generic;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server.Physics.Components;
using Content.Server._Starlight.Singularity.Components;
using Content.Server._Starlight.Singularity.EntitySystems;
using Content.Shared.CCVar;
using Content.Shared.Explosion.Components;
using Content.Shared._Starlight.Singularity.Components;
using Content.Shared.Singularity.Components;
using Content.Shared.Respawn;
using Content.Shared.Stacks;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Starlight.Singularity;

[TestFixture, TestOf(typeof(WhiteHoleSystem))]
public sealed class WhiteHoleSystemTests : GameTest
{
    private static readonly EntProtoId SingularityGeneratorPrototype = "SingularityGenerator";
    private static readonly EntProtoId EngineGeneratedSingularityPrototype = "SingularityEngineGenerated";

    /// <summary>
    /// Verifies that a singularity and its linked white hole are deleted on contact.
    /// </summary>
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

    /// <summary>
    /// Verifies that a generated singularity spirals around its local white hole.
    /// </summary>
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

    /// <summary>
    /// Verifies that an existing fixed white hole stays in place during periodic pair validation.
    /// </summary>
    [Test]
    public async Task FixedWhiteHoleRemainsFixedDuringPairValidation()
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();
        EntityUid singularity = default;
        EntityUid whiteHole = default;
        var fixedPosition = new Vector2(-100f, 0f);

        await server.WaitAssertion(() =>
        {
            singularity = server.EntMan.Spawn(
                EngineGeneratedSingularityPrototype,
                new MapCoordinates(new Vector2(100f, 0f), map.MapId));
        });

        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            var query = server.EntMan.EntityQueryEnumerator<WhiteHoleComponent>();
            while (query.MoveNext(out var uid, out var component))
            {
                if (component.LinkedSingularity != singularity)
                    continue;

                whiteHole = uid;
                component.FollowSingularity = false;
                server.System<SharedTransformSystem>().SetMapCoordinates(
                    uid,
                    new MapCoordinates(fixedPosition, map.MapId));
                break;
            }

            Assert.That(whiteHole, Is.Not.EqualTo(default(EntityUid)));
        });

        await Pair.RunTicksSync(70);

        await server.WaitAssertion(() =>
        {
            var component = server.EntMan.GetComponent<WhiteHoleComponent>(whiteHole);
            var position = server.System<SharedTransformSystem>().GetMapCoordinates(whiteHole).Position;

            Assert.That(component.FollowSingularity, Is.False);
            Assert.That(Vector2.Distance(position, fixedPosition), Is.LessThan(0.001f));
        });
    }

    /// <summary>
    /// Verifies that a grid-based orbit anchor follows grid movement without changing pair separation.
    /// </summary>
    [Test]
    public async Task GridOrbitAnchorTracksGridMovement()
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();
        EntityUid singularity = default;
        EntityUid whiteHole = default;
        var initialPairDistance = 0f;

        await server.WaitAssertion(() =>
        {
            singularity = server.EntMan.Spawn(
                EngineGeneratedSingularityPrototype,
                new MapCoordinates(new Vector2(100f, 0f), map.MapId));
        });

        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            var spiral = server.EntMan.GetComponent<SingularitySpiralComponent>(singularity);
            Assert.That(spiral.OrbitAnchorEntity, Is.EqualTo(map.Grid.Owner));

            var query = server.EntMan.EntityQueryEnumerator<WhiteHoleComponent>();
            while (query.MoveNext(out var uid, out var component))
            {
                if (component.LinkedSingularity != singularity)
                    continue;

                whiteHole = uid;
                break;
            }

            Assert.That(whiteHole, Is.Not.EqualTo(default(EntityUid)));

            var transform = server.System<SharedTransformSystem>();
            initialPairDistance = Vector2.Distance(
                transform.GetMapCoordinates(singularity).Position,
                transform.GetMapCoordinates(whiteHole).Position);

            var gridPosition = transform.GetMapCoordinates(map.Grid.Owner).Position;
            transform.SetMapCoordinates(
                map.Grid.Owner,
                new MapCoordinates(gridPosition + new Vector2(10f, 5f), map.MapId));
        });

        await Pair.RunTicksSync(1);

        await server.WaitAssertion(() =>
        {
            var transform = server.System<SharedTransformSystem>();
            var grid = server.EntMan.GetComponent<MapGridComponent>(map.Grid.Owner);
            var expectedAnchor = transform.ToMapCoordinates(
                new EntityCoordinates(map.Grid.Owner, grid.LocalAABB.Center)).Position;
            var spiral = server.EntMan.GetComponent<SingularitySpiralComponent>(singularity);
            var pairDistance = Vector2.Distance(
                transform.GetMapCoordinates(singularity).Position,
                transform.GetMapCoordinates(whiteHole).Position);

            Assert.That(Vector2.Distance(spiral.OrbitAnchor!.Value, expectedAnchor), Is.LessThan(0.001f));
            Assert.That(pairDistance, Is.EqualTo(initialPairDistance).Within(1f));

            var gridOrigin = transform.GetMapCoordinates(map.Grid.Owner).Position;
            var gridCenterOffset = expectedAnchor - gridOrigin;
            var singularityPosition = transform.GetMapCoordinates(singularity).Position;
            transform.SetMapCoordinates(
                map.Grid.Owner,
                new MapCoordinates(singularityPosition - gridCenterOffset, map.MapId));
        });

        await Pair.RunTicksSync(1);

        await server.WaitAssertion(() =>
        {
            var transform = server.System<SharedTransformSystem>();
            var spiral = server.EntMan.GetComponent<SingularitySpiralComponent>(singularity);
            var singularityPosition = transform.GetMapCoordinates(singularity).Position;
            var whiteHolePosition = transform.GetMapCoordinates(whiteHole).Position;

            Assert.That(Vector2.Distance(spiral.OrbitAnchor!.Value, singularityPosition), Is.GreaterThan(0.01f));
            Assert.That(Vector2.Distance(singularityPosition, whiteHolePosition), Is.GreaterThan(1.5f));
            Assert.That(server.EntMan.Deleted(singularity), Is.False);
        });
    }

    /// <summary>
    /// Verifies the level scaling of the annihilation explosion intensity.
    /// </summary>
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

    /// <summary>
    /// Verifies the singularity generator's default local-orbit prototype.
    /// </summary>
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
