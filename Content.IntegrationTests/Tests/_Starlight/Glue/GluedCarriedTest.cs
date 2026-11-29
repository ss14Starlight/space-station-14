using Content.IntegrationTests.Fixtures;
using Content.Shared.ActionBlocker;
using Content.Shared.Glue;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Components;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Starlight.Glue;

[TestFixture]
public sealed class GluedCarriedTest : GameTest
{
    [TestPrototypes] private const string Prototypes = @"
- type: entity
  id: GluedCarriedTestMob
  parent: MobHuman
  components:
  - type: Glued
    duration: 60
";

    [Test]
    public async Task GluedMobCannotActWhileHeld()
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await pair.RunTicksSync(5);

        var entityManager = server.ResolveDependency<IEntityManager>();
        var hands = entityManager.System<SharedHandsSystem>();
        var actionBlocker = entityManager.System<ActionBlockerSystem>();
        var glue = entityManager.System<GlueSystem>();
        var mapSystem = entityManager.System<SharedMapSystem>();

        await server.WaitAssertion(() =>
        {
            var holder = entityManager.SpawnAtPosition("MobHuman", map.GridCoords);
            var target = entityManager.SpawnAtPosition("GluedCarriedTestMob", map.GridCoords);
            entityManager.EnsureComponent<ItemComponent>(target);

            var holderHands = entityManager.GetComponent<HandsComponent>(holder);
            Assert.That(entityManager.HasComponent<GluedComponent>(target), Is.True);
            Assert.That(entityManager.HasComponent<MobStateComponent>(target), Is.True);
            Assert.That(actionBlocker.CanAttack(target), Is.True);
            Assert.That(
                hands.TryPickup(holder, target, holderHands.ActiveHandId!, checkActionBlocker: false, animate: false),
                Is.True);

            Assert.That(entityManager.HasComponent<UnremoveableComponent>(target), Is.True);
            Assert.That(entityManager.HasComponent<GluedCarriedComponent>(target), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(actionBlocker.CanMove(target), Is.False);
                Assert.That(actionBlocker.CanInteract(target, null), Is.False);
                Assert.That(actionBlocker.CanAttack(target), Is.False);
            });

            glue.RemoveGlued(target);
            Assert.That(entityManager.HasComponent<GluedCarriedComponent>(target), Is.False);
            Assert.Multiple(() =>
            {
                Assert.That(actionBlocker.CanInteract(target, null), Is.True);
                Assert.That(actionBlocker.CanAttack(target), Is.True);
            });

            Assert.That(
                hands.TryDrop(holder, target, checkActionBlocker: false, doDropInteraction: false),
                Is.True);
        });

        await pair.RunTicksSync(5);

        await server.WaitAssertion(() => mapSystem.DeleteMap(map.MapId));
    }
}
