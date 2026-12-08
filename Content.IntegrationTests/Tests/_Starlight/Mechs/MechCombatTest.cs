#nullable enable

using System.Linq;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server._Starlight.Mechs;
using Content.Server.Power.EntitySystems;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared._Starlight.Mechs.Components;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.MouseRotator;
using Content.Shared.Movement.Components;
using Content.Shared.PowerCell;
using Content.Shared.Vehicle.Systems;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Starlight.Mechs;

public sealed class MechCombatTest : InteractionTest
{
    private const string DamageType = "Blunt";

    protected override string PlayerPrototype => "MobHuman";

    [Test]
    public async Task WeaponsDrawFromMechCell()
    {
        await SpawnTarget("MechGygaxFilled");
        var mech = STarget!.Value;
        await RunTicks(5);

        await Server.WaitAssertion(() =>
        {
            var gun = Server.System<GunSystem>();
            var cells = Server.System<PowerCellSystem>();
            var battery = Server.System<BatterySystem>();
            var comp = SEntMan.GetComponent<MechComponent>(mech);

            var weapon = comp.EquipmentContainer.ContainedEntities
                .First(e => SEntMan.HasComponent<BatteryAmmoProviderComponent>(e));
            var provider = SEntMan.GetComponent<BatteryAmmoProviderComponent>(weapon);

            Assert.That(cells.TryGetBatteryFromSlot(mech, out var cell), Is.True);
            var (shots, max) = gun.GetShots((weapon, provider));
            using (Assert.EnterMultipleScope())
            {
                Assert.That(max, Is.EqualTo((int) (cell!.Value.Comp.MaxCharge / provider.FireCost)));
                Assert.That(shots, Is.GreaterThan(0));
            }

            battery.SetCharge((cell!.Value.Owner, cell.Value.Comp), 0f);
            (shots, _) = gun.GetShots((weapon, provider));
            Assert.That(shots, Is.Zero);
        });
    }

    [Test]
    public async Task PilotGunResolvesToSelectedWeapon()
    {
        await SpawnTarget("MechGygaxFilled");
        var mech = STarget!.Value;
        await RunTicks(5);

        await Server.WaitAssertion(() => Assert.That(Server.System<VehicleSystem>().TryEnter(mech, SPlayer), Is.True));

        await RunTicks(5);

        await Server.WaitAssertion(() =>
        {
            var gun = Server.System<GunSystem>();
            var mechSystem = Server.System<MechSystem>();
            var comp = SEntMan.GetComponent<MechComponent>(mech);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(comp.SelectedEquipment, Is.Not.Null);
                Assert.That(gun.TryGetGun(SPlayer, out var selected), Is.True);
                Assert.That(selected.Owner, Is.EqualTo(comp.SelectedEquipment));

                mechSystem.CycleEquipment((mech, comp));
                Assert.That(gun.TryGetGun(SPlayer, out selected), Is.True);
                Assert.That(selected.Owner, Is.EqualTo(comp.SelectedEquipment));

                Assert.That(Server.System<VehicleSystem>().TryExit(mech), Is.True);
            }
        });

        await RunTicks(5);

        await Server.WaitAssertion(() => Assert.That(Server.System<GunSystem>().TryGetGun(SPlayer, out _), Is.False));
    }

    [Test]
    public async Task MechFacesCursorWhilePilotInCombatMode()
    {
        await SpawnTarget("MechGygaxFilled");
        var mech = STarget!.Value;
        await RunTicks(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.System<VehicleSystem>().TryEnter(mech, SPlayer), Is.True);
            Server.System<SharedCombatModeSystem>().SetInCombatMode(SPlayer, true);
        });

        await RunTicks(5);

        await Server.WaitAssertion(() =>
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(SEntMan.HasComponent<MouseRotatorComponent>(mech), Is.True);
                Assert.That(SEntMan.HasComponent<NoRotateOnMoveComponent>(mech), Is.True);
            }

            Server.System<SharedCombatModeSystem>().SetInCombatMode(SPlayer, false);
        });

        await RunTicks(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<MouseRotatorComponent>(mech), Is.False);
            Server.System<SharedCombatModeSystem>().SetInCombatMode(SPlayer, true);
            Assert.That(Server.System<VehicleSystem>().TryExit(mech), Is.True);
        });

        await RunTicks(5);

        await Server.WaitAssertion(() => Assert.That(SEntMan.HasComponent<MouseRotatorComponent>(mech), Is.False));
    }

    [Test]
    public async Task DirectionalArmorModifiesDamage()
    {
        await SpawnTarget("MechGygax");
        var mech = STarget!.Value;
        await RunTicks(5);

        await Server.WaitAssertion(() =>
        {
            var mechSystem = Server.System<MechSystem>();
            var xformSystem = Server.System<SharedTransformSystem>();
            var armor = SEntMan.GetComponent<MechArmorComponent>(mech);

            xformSystem.SetLocalRotation(mech, -Angle.FromDegrees(90));
            Assert.That(mechSystem.GetDirectionalModifier((mech, armor), SPlayer), Is.EqualTo(armor.FrontModifier));

            xformSystem.SetLocalRotation(mech, Angle.FromDegrees(90));
            Assert.That(mechSystem.GetDirectionalModifier((mech, armor), SPlayer), Is.EqualTo(armor.BackModifier));

            xformSystem.SetLocalRotation(mech, Angle.Zero);
            Assert.That(mechSystem.GetDirectionalModifier((mech, armor), SPlayer), Is.EqualTo(armor.SideModifier));
        });
    }

    [Test]
    public async Task BackHitsDealMoreDamageThanFrontHits()
    {
        await SpawnTarget("MechGygax");
        var mech = STarget!.Value;
        await RunTicks(5);

        await Server.WaitAssertion(() =>
        {
            var damageable = Server.System<DamageableSystem>();
            var xformSystem = Server.System<SharedTransformSystem>();
            var protoMan = Server.ProtoMan;
            var damage = new DamageSpecifier(protoMan.Index<DamageTypePrototype>(DamageType), 20);

            xformSystem.SetLocalRotation(mech, -Angle.FromDegrees(90));
            damageable.TryChangeDamage(mech, damage, origin: SPlayer);
            var front = damageable.GetTotalDamage(mech);

            damageable.SetAllDamage(mech, 0);
            xformSystem.SetLocalRotation(mech, Angle.FromDegrees(90));
            damageable.TryChangeDamage(mech, damage, origin: SPlayer);
            var back = damageable.GetTotalDamage(mech);

            Assert.That(back, Is.GreaterThan(front));
        });
    }
}
