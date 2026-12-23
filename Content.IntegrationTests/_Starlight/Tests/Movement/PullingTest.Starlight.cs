#nullable enable
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.Input;
using Content.Shared.Movement.Pulling.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;

// ReSharper disable once CheckNamespace
namespace Content.IntegrationTests.Tests.Movement;

public sealed partial class PullingTest : MovementTest
{
    [TestCase("MobHuman")]
    [TestCase("MobCorgi")]
    public async Task PullWhileInWheelchair(string targetPrototype)
    {
        var wheelchair = EntityUid.Invalid;
        await Server.WaitAssertion(() =>
        {
            wheelchair = SEntMan.SpawnAtPosition("VehicleWheelchair", ToServer(PlayerCoords));
            var buckle = SEntMan.System<SharedBuckleSystem>();
            Assert.That(buckle.TryBuckle(SPlayer, SPlayer, wheelchair), Is.True);
        });

        var target = await SpawnTarget(targetPrototype);
        await PressKey(ContentKeyFunctions.TryPullObject);
        await RunTicks(5);

        Assert.That(Comp<PullableComponent>().Puller, Is.EqualTo(SPlayer));
        var initialTargetX = Transform.GetWorldPosition(ToServer(target)).X;

        await Move(DirectionFlag.West, 1.5f);

        Assert.Multiple(() =>
        {
            Assert.That(Comp<BuckleComponent>(Player).BuckledTo, Is.EqualTo(wheelchair));
            Assert.That(Comp<PullableComponent>().Puller, Is.EqualTo(SPlayer));
            Assert.That(Transform.GetWorldPosition(ToServer(target)).X, Is.LessThan(initialTargetX - 0.75f));
            Assert.That(Delta(), Is.InRange(0.5f, 1.4f));
        });

        await Client.WaitAssertion(() =>
        {
            var transform = CEntMan.System<SharedTransformSystem>();
            var distance = transform.GetWorldPosition(ToClient(target)).X - transform.GetWorldPosition(CPlayer).X;
            Assert.That(distance, Is.InRange(0.5f, 1.4f));
        });
    }
}
