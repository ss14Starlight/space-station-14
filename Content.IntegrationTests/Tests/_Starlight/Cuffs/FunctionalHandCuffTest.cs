using Content.IntegrationTests.Fixtures;
using Content.Server.Cuffs;
using Content.Shared.Cuffs.Components;
using Content.Shared.DoAfter;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Starlight.Cuffs;

[TestFixture, TestOf(typeof(CuffableComponent))]
public sealed class FunctionalHandCuffTest : GameTest
{
    // editorconfig-checker-disable
    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  id: FunctionalHandCuffDummy
  components:
  - type: Cuffable
  - type: Hands
    hands:
      hand_right:
        location: Right
      hand_left:
        location: Left
    sortedHands:
    - hand_right
    - hand_left
  - type: ComplexInteraction

- type: entity
  id: OneHandCuffDummy
  components:
  - type: Cuffable
  - type: Hands
    hands:
      hand_right:
        location: Right
    sortedHands:
    - hand_right
  - type: ComplexInteraction
  - type: DoAfter

- type: entity
  id: FunctionalHandCuffsDummy
  components:
  - type: Item
  - type: Handcuff
";
    // editorconfig-checker-enable

    /// <summary>
    /// Deployed cyberlimb items add functional hands; cuffing both real hands must still fully restrain.
    /// </summary>
    [Test]
    public async Task FunctionalHandsDontNeedCuffs()
    {
        var pair = Pair;
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var cuffSys = entMan.System<CuffableSystem>();
            var handsSys = entMan.System<SharedHandsSystem>();

            var target = entMan.Spawn("FunctionalHandCuffDummy", map.MapCoords);
            var cuffs = entMan.Spawn("FunctionalHandCuffsDummy", map.MapCoords);
            var secondCuffs = entMan.Spawn("FunctionalHandCuffsDummy", map.MapCoords);
            var cuffable = entMan.GetComponent<CuffableComponent>(target);

            handsSys.AddHand(target, "functional_test", HandLocation.Functional);

            Assert.That(cuffSys.TryAddNewCuffs(target, target, cuffs, cuffable), "First cuffs weren't applied");
            Assert.Multiple(() =>
            {
                Assert.That(cuffable.CanStillInteract, Is.False, "Functional hand kept a cuffed target free");
                Assert.That(cuffSys.IsCuffed((target, cuffable)), Is.True);
                Assert.That(cuffSys.TryAddNewCuffs(target, target, secondCuffs, cuffable), Is.False,
                    "Second cuffs were applied to a functional hand");
            });
        });
    }

    [Test]
    public async Task OneHandCuffsOnceAndRejectsAnotherAttempt()
    {
        var pair = Pair;
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var cuffSys = entMan.System<CuffableSystem>();
            var handsSys = entMan.System<SharedHandsSystem>();
            var target = entMan.Spawn("OneHandCuffDummy", map.MapCoords);
            var user = entMan.Spawn("OneHandCuffDummy", map.MapCoords);
            var cuffs = entMan.Spawn("FunctionalHandCuffsDummy", map.MapCoords);
            var retryCuffs = entMan.Spawn("FunctionalHandCuffsDummy", map.MapCoords);
            var cuffable = entMan.GetComponent<CuffableComponent>(target);
            var userHands = entMan.GetComponent<HandsComponent>(user);
            handsSys.DoPickup(user, "hand_right", retryCuffs, userHands);

            Assert.That(cuffSys.TryAddNewCuffs(target, user, cuffs, cuffable), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(cuffable.CuffedHandCount, Is.EqualTo(1));
                Assert.That(cuffable.CanStillInteract, Is.False);
            });

            Assert.That(cuffSys.TryCuffing(user, target, retryCuffs), Is.True);
            Assert.That(entMan.GetComponent<DoAfterComponent>(user).DoAfters, Has.Count.EqualTo(0));
        });
    }
}
