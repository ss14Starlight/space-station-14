using System;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Starlight.Lock;
using Content.Server._Starlight.Lock.Systems;
using Content.Server.Decals;
using Content.Server.Wires;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Storage.Components;
using Content.Shared.Wires;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Random;

namespace Content.IntegrationTests.Tests._Starlight.Lock;

[TestFixture]
[TestOf(typeof(LockTamperProtectionSystem))]
public sealed class LockTamperProtectionTest : GameTest
{
    [TestPrototypes] private const string Prototypes = """
        - type: entity
            id: LockTamperTestNestedContainer
            components:
            - type: ContainerContainer
                containers:
                    contents: !type:Container {}

        - type: entity
            id: LockTamperTestActor
            components:
            - type: Damageable
            - type: Injurable
            damageContainer: Inorganic

        - type: entity
            id: LockTamperTestMindHolder
            components:
            - type: MindContainer

        - type: entity
            parent: CrateSecgear
            id: LockTamperTestUnlockedCrate
            components:
            - type: Lock
            locked: false

        - type: entity
            parent: MobHuman
            id: LockTamperTestBody
        """;

    [Test]
    public async Task WireAssignmentsAreStablePerPrototype()
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var random = server.ResolveDependency<IRobustRandom>();

        EntityUid secgearA = default;
        EntityUid secgearB = default;
        EntityUid engineering = default;

        await server.WaitPost(() =>
        {
            random.SetSeed(12345);
            secgearA = server.EntMan.SpawnEntity("CrateSecgear", map.GridCoords);
            secgearB = server.EntMan.SpawnEntity("CrateSecgear", map.GridCoords);
            engineering = server.EntMan.SpawnEntity("CrateEngineeringSecure", map.GridCoords);
        });

        await server.WaitRunTicks(1);

        await server.WaitAssertion(() =>
        {
            var secgearSetup = GetWireSetup(server.EntMan, secgearA);
            Assert.That(GetWireSetup(server.EntMan, secgearB), Is.EqualTo(secgearSetup));
            Assert.That(GetWireSetup(server.EntMan, engineering), Is.Not.EqualTo(secgearSetup));
        });
    }

    [TestCase(WiresAction.Cut, true, true)]
    [TestCase(WiresAction.Pulse, true, true)]
    [TestCase(WiresAction.Pulse, false, true)]
    [TestCase(WiresAction.Cut, true, false)]
    [TestCase(WiresAction.Pulse, true, false)]
    public async Task TamperWireFollowsItsConfiguredDetonationChance(
        WiresAction action,
        bool pulseWouldDetonate,
        bool locked)
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var pulseSeed = action == WiresAction.Pulse ? FindPulseSeed(pulseWouldDetonate) : 0;
        var shouldDetonate = locked && (action == WiresAction.Cut || pulseWouldDetonate);
        var random = server.ResolveDependency<IRobustRandom>();

        EntityUid crate = default;
        EntityUid actor = default;
        EntityUid nearbyActor = default;
        EntityUid distantActor = default;
        EntityUid mindHolder = default;
        EntityUid brain = default;
        EntityUid body = default;
        EntityUid nukeDisk = default;
        EntityUid nestedContainer = default;
        EntityUid nestedItem = default;

        await server.WaitPost(() =>
        {
            crate = server.EntMan.SpawnEntity(
                locked ? "CrateSecgear" : "LockTamperTestUnlockedCrate",
                map.GridCoords);
            actor = server.EntMan.SpawnEntity("LockTamperTestActor", map.GridCoords);
            nearbyActor = server.EntMan.SpawnEntity(
                "LockTamperTestActor",
                map.GridCoords.Offset(new Vector2(1, 0)));
            distantActor = server.EntMan.SpawnEntity(
                "LockTamperTestActor",
                map.GridCoords.Offset(new Vector2(3, 0)));
            mindHolder = server.EntMan.SpawnEntity("LockTamperTestMindHolder", map.GridCoords);
            brain = server.EntMan.SpawnEntity("OrganHumanBrain", map.GridCoords);
            body = server.EntMan.SpawnEntity("LockTamperTestBody", map.GridCoords);
            nukeDisk = server.EntMan.SpawnEntity("NukeDisk", map.GridCoords);
            nestedContainer = server.EntMan.SpawnEntity("LockTamperTestNestedContainer", map.GridCoords);
            nestedItem = server.EntMan.SpawnEntity("SheetSteel1", map.GridCoords);
        });

        await server.WaitRunTicks(1);

        Wire wire = default!;
        await server.WaitPost(() =>
        {
            var containers = server.System<SharedContainerSystem>();
            var entityStorage = server.EntMan.GetComponent<EntityStorageComponent>(crate);
            var nestedContents = server.EntMan.GetComponent<ContainerManagerComponent>(nestedContainer)
                .Containers["contents"];

            Assert.That(containers.Insert(nestedItem, nestedContents, force: true), Is.True);
            Assert.That(containers.Insert(mindHolder, nestedContents, force: true), Is.True);
            Assert.That(containers.Insert(brain, nestedContents, force: true), Is.True);
            Assert.That(containers.Insert(body, nestedContents, force: true), Is.True);
            Assert.That(containers.Insert(nukeDisk, nestedContents, force: true), Is.True);
            Assert.That(containers.Insert(nestedContainer, entityStorage.Contents, force: true), Is.True);

            var wires = server.EntMan.GetComponent<WiresComponent>(crate);
            var detonatorWires = wires.WiresList.Where(w => w.Action is LockTamperWireAction).ToArray();
            Assert.That(detonatorWires, Has.Length.EqualTo(2));
            wire = detonatorWires[0];

            if (action == WiresAction.Cut)
                Assert.That(wire.Action!.Cut(actor, wire), Is.True);
            else
            {
                random.SetSeed(pulseSeed);
                wire.Action!.Pulse(actor, wire);
            }
        });

        Assert.That(server.EntMan.IsQueuedForDeletion(crate), Is.EqualTo(shouldDetonate));
        Assert.That(server.EntMan.IsQueuedForDeletion(nestedContainer), Is.EqualTo(shouldDetonate));
        Assert.That(server.EntMan.IsQueuedForDeletion(nestedItem), Is.EqualTo(shouldDetonate));
        Assert.That(server.EntMan.IsQueuedForDeletion(mindHolder), Is.False);
        Assert.That(server.EntMan.IsQueuedForDeletion(brain), Is.False);
        Assert.That(server.EntMan.IsQueuedForDeletion(body), Is.False);
        Assert.That(server.EntMan.IsQueuedForDeletion(nukeDisk), Is.False);

        if (!shouldDetonate)
        {
            var damageable = server.System<DamageableSystem>();
            Assert.That(damageable.GetTotalDamage(actor), Is.EqualTo(FixedPoint2.Zero));
            Assert.That(damageable.GetTotalDamage(nearbyActor), Is.EqualTo(FixedPoint2.Zero));
            Assert.That(damageable.GetTotalDamage(distantActor), Is.EqualTo(FixedPoint2.Zero));

            await server.WaitRunTicks(5);
            Assert.That(server.EntMan.Deleted(crate), Is.False);
            Assert.That(server.EntMan.Deleted(nestedContainer), Is.False);
            Assert.That(server.EntMan.Deleted(nestedItem), Is.False);
            return;
        }

        var crateTransform = server.EntMan.GetComponent<TransformComponent>(crate);
        Assert.That(crateTransform.GridUid, Is.Not.Null);
        var gridUid = crateTransform.GridUid!.Value;
        var crateCoordinates = crateTransform.Coordinates;
        await server.WaitRunTicks(5);

        var damageSystem = server.System<DamageableSystem>();
        var actorDamage = damageSystem.GetAllDamage(actor);
        Assert.That(actorDamage.DamageDict.TryGetValue("Blunt", out var actorBlunt), Is.True, actorDamage.ToString());
        Assert.That(actorBlunt, Is.EqualTo(FixedPoint2.New(10)));
        Assert.That(actorDamage.DamageDict.TryGetValue("Heat", out var actorHeat), Is.True, actorDamage.ToString());
        Assert.That(actorHeat, Is.EqualTo(FixedPoint2.New(10)));
        Assert.That(actorDamage["Shock"], Is.EqualTo(FixedPoint2.New(10)));

        var nearbyDamage = damageSystem.GetAllDamage(nearbyActor);
        Assert.That(nearbyDamage.DamageDict.TryGetValue("Blunt", out var nearbyBlunt), Is.True,
            nearbyDamage.ToString());
        Assert.That(nearbyBlunt, Is.GreaterThan(FixedPoint2.Zero));
        Assert.That(nearbyDamage.DamageDict.TryGetValue("Heat", out var nearbyHeat), Is.True, nearbyDamage.ToString());
        Assert.That(nearbyHeat, Is.GreaterThan(FixedPoint2.Zero));
        Assert.That(damageSystem.GetTotalDamage(distantActor), Is.EqualTo(FixedPoint2.Zero));

        var burntDecals = server.System<DecalSystem>().GetDecalsInRange(
            gridUid,
            crateCoordinates.Position,
            1f,
            decal => decal.Id.StartsWith("burnt"));
        Assert.That(burntDecals, Is.Not.Empty);

        var steelDebris = server.System<EntityLookupSystem>()
            .GetEntitiesInRange(crateCoordinates, 1.5f, LookupFlags.All | LookupFlags.Approximate)
            .Where(uid => !server.EntMan.IsQueuedForDeletion(uid)
                && server.EntMan.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID == "SheetSteel1")
            .ToArray();
        Assert.That(steelDebris, Has.Length.EqualTo(1));
        Assert.That(server.System<SharedContainerSystem>().IsEntityInContainer(steelDebris[0]), Is.False);

        await server.WaitRunTicks(5);

        Assert.That(server.EntMan.Deleted(crate), Is.True);
        Assert.That(server.EntMan.Deleted(nestedContainer), Is.True);
        Assert.That(server.EntMan.Deleted(nestedItem), Is.True);
        Assert.That(server.EntMan.Deleted(mindHolder), Is.False);
        Assert.That(server.EntMan.Deleted(brain), Is.False);
        Assert.That(server.EntMan.Deleted(body), Is.False);
        Assert.That(server.EntMan.Deleted(nukeDisk), Is.False);
        Assert.That(server.System<SharedContainerSystem>().IsEntityInContainer(mindHolder), Is.False);
        Assert.That(server.System<SharedContainerSystem>().IsEntityInContainer(brain), Is.False);
        Assert.That(server.System<SharedContainerSystem>().IsEntityInContainer(body), Is.False);
        Assert.That(server.System<SharedContainerSystem>().IsEntityInContainer(nukeDisk), Is.False);
    }

    private static int FindPulseSeed(bool shouldDetonate)
    {
        for (var seed = 0; seed < 1000; seed++)
        {
            var random = new RobustRandom();
            random.SetSeed(seed);
            if (random.Prob(0.5f) == shouldDetonate)
                return seed;
        }

        throw new InvalidOperationException("Unable to find a seed for the requested pulse result.");
    }

    private static string[] GetWireSetup(IEntityManager entityManager, EntityUid uid)
        => entityManager.GetComponent<WiresComponent>(uid).WiresList
            .Select(wire => $"{wire.Color}:{wire.Letter}:{wire.Action?.GetType().Name ?? "dummy"}")
            .ToArray();
}
