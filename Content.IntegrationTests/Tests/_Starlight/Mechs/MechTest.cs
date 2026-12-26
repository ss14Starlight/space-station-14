#nullable enable

using Content.IntegrationTests.Tests.Interaction;
using Content.Server._Starlight.Mechs;
using Content.Shared._Starlight.Mechs.Components;
using System.Numerics;
using Content.Shared.Interaction.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.Vehicle.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Physics.Systems;

namespace Content.IntegrationTests.Tests._Starlight.Mechs;

public sealed class MechTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [Test]
    public async Task PilotEntersCyclesEquipmentAndExits()
    {
        await SpawnTarget("MechRipleyFilled");
        var mech = STarget!.Value;
        await RunTicks(5);

        await Server.WaitAssertion(() =>
        {
            var clamp = SEntMan.SpawnAttachedTo("MechEquipmentClamp", SEntMan.GetComponent<TransformComponent>(mech).Coordinates);
            Assert.That(Server.System<MechSystem>().TryInsertEquipment((mech, SEntMan.GetComponent<MechComponent>(mech)), clamp), Is.True);

            var vehicle = Server.System<VehicleSystem>();
            Assert.That(vehicle.TryEnter(mech, SPlayer), Is.True);
        });

        await RunTicks(5);

        await Server.WaitAssertion(() =>
        {
            var vehicle = Server.System<VehicleSystem>();
            var mechSystem = Server.System<MechSystem>();
            var comp = SEntMan.GetComponent<MechComponent>(mech);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(vehicle.GetOperatorOrNull(mech), Is.EqualTo(SPlayer));
                Assert.That(SEntMan.GetComponent<MechPilotComponent>(SPlayer).Mech, Is.EqualTo(mech));
                Assert.That(SEntMan.GetComponent<InteractionRelayComponent>(SPlayer).RelayEntity, Is.EqualTo(mech));
                Assert.That(comp.Powered, Is.True);
                Assert.That(comp.EquipmentContainer.Count, Is.EqualTo(2));
                Assert.That(comp.SelectedEquipment, Is.EqualTo(comp.EquipmentContainer.ContainedEntities[0]));
            }

            mechSystem.CycleEquipment((mech, comp));
            Assert.That(comp.SelectedEquipment, Is.EqualTo(comp.EquipmentContainer.ContainedEntities[1]));
            mechSystem.CycleEquipment((mech, comp));
            using (Assert.EnterMultipleScope())
            {
                Assert.That(comp.SelectedEquipment, Is.Null);

                Assert.That(vehicle.TryExit(mech), Is.True);
            }
        });

        await RunTicks(5);

        await Server.WaitAssertion(() =>
        {
            var vehicle = Server.System<VehicleSystem>();
            using (Assert.EnterMultipleScope())
            {
                Assert.That(vehicle.HasOperator(mech), Is.False);
                Assert.That(SEntMan.HasComponent<MechPilotComponent>(SPlayer), Is.False);
                Assert.That(SEntMan.HasComponent<InteractionRelayComponent>(SPlayer), Is.False);
            }
        });
    }

    [Test]
    public async Task MechWithoutCellIsUnpowered()
    {
        await SpawnTarget("MechRipley");
        var mech = STarget!.Value;
        await RunTicks(30);

        await Server.WaitAssertion(() => Assert.That(SEntMan.GetComponent<MechComponent>(mech).Powered, Is.False));
    }

    [Test]
    public async Task MovingOnLastChargeDrainsCell()
    {
        await SpawnTarget("MechRipleyFilled");
        var mech = STarget!.Value;
        await RunTicks(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.System<VehicleSystem>().TryEnter(mech, SPlayer), Is.True);

            Assert.That(Server.System<PowerCellSystem>().TryGetBatteryFromSlot(mech, out var battery), Is.True);
            Server.System<SharedBatterySystem>().SetCharge(battery!.Value.AsNullable(), 1f);
        });

        var physics = Server.System<SharedPhysicsSystem>();
        for (var i = 0; i < 40; i++)
        {
            await Server.WaitPost(() => physics.SetLinearVelocity(mech, new Vector2(1f, 0f)));
            await RunTicks(1);
        }

        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.System<PowerCellSystem>().TryGetBatteryFromSlot(mech, out var battery), Is.True);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(Server.System<SharedBatterySystem>().GetCharge(battery!.Value.AsNullable()), Is.Zero);
                Assert.That(SEntMan.GetComponent<MechComponent>(mech).Powered, Is.False);
            }
        });
    }
}
