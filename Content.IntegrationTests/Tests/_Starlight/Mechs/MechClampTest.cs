#nullable enable

using System.Numerics;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.CombatMode;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Damage.Systems;
using Content.Shared.Interaction;
using Content.Shared.Stunnable;
using Content.Shared.Vehicle.Systems;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Starlight.Mechs;

public sealed class MechClampTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    private async Task<EntityUid> EnterRipley()
    {
        await SpawnTarget("MechRipleyFilled");
        var mech = STarget!.Value;
        await RunTicks(5);

        await Server.WaitAssertion(() => Assert.That(Server.System<VehicleSystem>().TryEnter(mech, SPlayer), Is.True));
        await RunTicks(5);
        return mech;
    }

    private EntityUid SpawnNextTo(EntityUid mech, string proto)
    {
        var coords = SEntMan.GetComponent<TransformComponent>(mech).Coordinates.Offset(new Vector2(1f, 0f));
        return SEntMan.SpawnAttachedTo(proto, coords);
    }

    private void Click(EntityUid mech, EntityUid target)
    {
        Server.System<SharedInteractionSystem>()
            .UserInteraction(mech, SEntMan.GetComponent<TransformComponent>(target).Coordinates, target);
    }

    [Test]
    public async Task PacifiedPilotCanNotSqueeze()
    {
        var mech = await EnterRipley();

        await Server.WaitAssertion(() =>
        {
            var damageable = Server.System<DamageableSystem>();
            Server.System<SharedCombatModeSystem>().SetInCombatMode(SPlayer, true);

            var pacifiedVictim = SpawnNextTo(mech, "MobHuman");
            SEntMan.EnsureComponent<PacifiedComponent>(SPlayer);
            Assert.That(Server.System<SharedCombatModeSystem>().IsInCombatMode(SPlayer), Is.True);
            Click(mech, pacifiedVictim);
            Assert.That(damageable.GetTotalDamage(pacifiedVictim).Float(), Is.Zero);

            SEntMan.RemoveComponent<PacifiedComponent>(SPlayer);
            Server.System<SharedCombatModeSystem>().SetInCombatMode(SPlayer, true);
            var victim = SpawnNextTo(mech, "MobHuman");
            Click(mech, victim);
            Assert.That(damageable.GetTotalDamage(victim).Float(), Is.Positive);
        });
    }

    [Test]
    public async Task GrabFailsIfPilotLosesControl()
    {
        var mech = await EnterRipley();
        EntityUid grabbed = default;
        EntityUid blocked = default;

        await Server.WaitPost(() =>
        {
            grabbed = SpawnNextTo(mech, "Crowbar");
            Click(mech, grabbed);
        });

        await RunTicks(200);

        await Server.WaitPost(() =>
        {
            blocked = SpawnNextTo(mech, "Crowbar");
            Click(mech, blocked);

            SEntMan.EnsureComponent<StunnedComponent>(SPlayer);
        });

        await RunTicks(200);

        await Server.WaitAssertion(() =>
        {
            var container = Server.System<SharedContainerSystem>();
            using (Assert.EnterMultipleScope())
            {
                Assert.That(Server.System<VehicleSystem>().GetOperatorOrNull(mech), Is.EqualTo(SPlayer));
                Assert.That(container.IsEntityInContainer(grabbed), Is.True);
                Assert.That(container.IsEntityInContainer(blocked), Is.False);
            }
        });
    }
}
