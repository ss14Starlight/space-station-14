#nullable enable

using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared._Starlight.Mechs.Equipment;
using Content.Shared.CombatMode;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Damage.Systems;
using Content.Shared.Interaction;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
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

    private void Click(EntityUid mech, EntityUid target) => Server.System<SharedInteractionSystem>().UserInteraction(mech, SEntMan.GetComponent<TransformComponent>(target).Coordinates, target);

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

    private float GetCharge(EntityUid mech)
    {
        Assert.That(Server.System<PowerCellSystem>().TryGetBatteryFromSlot(mech, out var battery), Is.True);
        return Server.System<SharedBatterySystem>().GetCharge(battery!.Value.AsNullable());
    }

    [Test]
    public async Task RefusedGrabKeepsCharge()
    {
        var mech = await EnterRipley();
        EntityUid chair = default;
        float charge = default;

        await Server.WaitPost(() =>
        {
            chair = SpawnNextTo(mech, "ChairFolding");
            charge = GetCharge(mech);
            Click(mech, chair);
        });

        await RunTicks(100);

        await Server.WaitAssertion(() =>
        {
            var clamp = SEntMan.EntityQuery<MechClampComponent>().First();
            using (Assert.EnterMultipleScope())
            {
                Assert.That(Server.System<SharedContainerSystem>().IsEntityInContainer(chair), Is.False);

                // Idle drain still runs, so only the grab cost itself must be missing.
                Assert.That(charge - GetCharge(mech), Is.LessThan(clamp.GrabCharge));
            }
        });
    }

    [Test]
    public async Task UnloadRejectsFarDestination()
    {
        var mech = await EnterRipley();
        EntityUid cargo = default;

        await Server.WaitPost(() =>
        {
            cargo = SpawnNextTo(mech, "Crowbar");
            Click(mech, cargo);
        });

        await RunTicks(100);

        await Server.WaitAssertion(() =>
        {
            var container = Server.System<SharedContainerSystem>();
            var interaction = Server.System<SharedInteractionSystem>();
            var mechCoords = SEntMan.GetComponent<TransformComponent>(mech).Coordinates;
            Assert.That(container.IsEntityInContainer(cargo), Is.True);

            // Clicking the mech itself passes the reach check for any coordinates.
            interaction.UserInteraction(mech, mechCoords.Offset(new Vector2(20f, 0f)), mech);
            Assert.That(container.IsEntityInContainer(cargo), Is.True);

            interaction.UserInteraction(mech, mechCoords.Offset(new Vector2(1f, 0f)), mech);
            Assert.That(container.IsEntityInContainer(cargo), Is.False);
        });
    }
}
