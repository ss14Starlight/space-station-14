using System.Linq;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests.Buckle;

public sealed partial class BuckleTest
{
    [TestCase(false)] // Starlight
    [TestCase(true)] // Starlight
    public async Task BuckleInteractUnbuckleOther(bool clickOccupant)
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap(); // Starlight

        var entMan = server.ResolveDependency<IServerEntityManager>();
        var buckleSystem = entMan.System<SharedBuckleSystem>();

        EntityUid user = default;
        EntityUid victim = default;
        EntityUid chair = default;
        BuckleComponent buckle = null;
        StrapComponent strap = null;

        await server.WaitAssertion(() =>
        {
            // Starlight start
            user = entMan.SpawnAtPosition(BuckleDummyId, map.GridCoords);
            victim = entMan.SpawnAtPosition(BuckleDummyId, map.GridCoords);
            chair = entMan.SpawnAtPosition(StrapDummyId, map.GridCoords);
            var doAfter = entMan.EnsureComponent<DoAfterComponent>(user);
            // Starlight end

            Assert.That(entMan.TryGetComponent(victim, out buckle));
            Assert.That(entMan.TryGetComponent(chair, out strap));

#pragma warning disable RA0002
            buckle.Delay = TimeSpan.Zero;
#pragma warning restore RA0002

            // Buckle victim to chair
            Assert.That(buckleSystem.TryBuckle(victim, user, chair, buckle));
            Assert.Multiple(() =>
            {
                Assert.That(buckle.BuckledTo, Is.EqualTo(chair), "Victim did not get buckled to the chair.");
                Assert.That(buckle.Buckled, "Victim is not buckled.");
                Assert.That(strap.BuckledEntities, Does.Contain(victim), "Chair does not have victim buckled to it.");
            });

            // Starlight start
            var target = clickOccupant ? victim : chair;
            var interact = new InteractHandEvent(user, target);
            entMan.EventBus.RaiseLocalEvent(target, interact);
            Assert.That(interact.Handled, Is.True);
            Assert.That(buckle.BuckledTo, Is.EqualTo(chair));
            Assert.That(doAfter.DoAfters.Values.Single().Args.Delay, Is.EqualTo(TimeSpan.FromSeconds(strap.BuckleDoafterTime)));
        });

        await PoolManager.WaitUntil(server, () => !buckle.Buckled, maxTicks: 180, tickStep: 5);

        await server.WaitAssertion(() => Assert.Multiple(() => // Starlight end
            {
                Assert.That(buckle.BuckledTo, Is.Null);
                Assert.That(buckle.Buckled, Is.False);
                Assert.That(strap.BuckledEntities, Does.Not.Contain(victim));
            }));
    }

    [Test]
    public async Task BuckleInteractBuckleUnbuckleSelf()
    {
        var pair = Pair;
        var server = pair.Server;

        var entMan = server.ResolveDependency<IServerEntityManager>();

        EntityUid user = default;
        EntityUid chair = default;
        BuckleComponent buckle = null;
        StrapComponent strap = null;

        await server.WaitAssertion(() =>
        {
            user = entMan.SpawnEntity(BuckleDummyId, MapCoordinates.Nullspace);
            chair = entMan.SpawnEntity(StrapDummyId, MapCoordinates.Nullspace);

            Assert.That(entMan.TryGetComponent(user, out buckle));
            Assert.That(entMan.TryGetComponent(chair, out strap));

#pragma warning disable RA0002
            buckle.Delay = TimeSpan.Zero;
#pragma warning restore RA0002

            // Buckle user to chair
            entMan.EventBus.RaiseLocalEvent(chair, new InteractHandEvent(user, chair));
            Assert.Multiple(() =>
            {
                Assert.That(buckle.BuckledTo, Is.EqualTo(chair), "Victim did not get buckled to the chair.");
                Assert.That(buckle.Buckled, "Victim is not buckled.");
                Assert.That(strap.BuckledEntities, Does.Contain(user), "Chair does not have victim buckled to it.");
            });

            // InteractHand with chair to unbuckle
            entMan.EventBus.RaiseLocalEvent(chair, new InteractHandEvent(user, chair));
            Assert.Multiple(() =>
            {
                Assert.That(buckle.BuckledTo, Is.Null);
                Assert.That(buckle.Buckled, Is.False);
                Assert.That(strap.BuckledEntities, Does.Not.Contain(user));
            });
        });
    }
}
