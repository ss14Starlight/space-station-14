#nullable enable

using System.Linq;
using System.Numerics;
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
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Client.GameObjects;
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
    public async Task PilotSightUsesSelectedWeapon()
    {
        await SpawnTarget("MechGygaxFilled");
        var mech = STarget!.Value;
        await RunTicks(5);

        await Client.WaitAssertion(() =>
            Assert.That(Client.System<Content.Client._Starlight.Mechs.MechSystem>().GetPilotWeapon(), Is.Null));

        await Server.WaitAssertion(() => Assert.That(Server.System<VehicleSystem>().TryEnter(mech, SPlayer), Is.True));
        await RunTicks(5);

        var first = await AssertSightFollowsSelection();
        await Server.WaitPost(() =>
            Server.System<MechSystem>().CycleEquipment((mech, SEntMan.GetComponent<MechComponent>(mech))));
        await RunTicks(5);

        var second = await AssertSightFollowsSelection();
        Assert.That(second, Is.Not.EqualTo(first));

        await Server.WaitPost(() =>
        {
            var comp = SEntMan.GetComponent<MechComponent>(mech);
            while (comp.SelectedEquipment != null)
            {
                Server.System<MechSystem>().CycleEquipment((mech, comp));
            }
        });
        await RunTicks(5);

        await Client.WaitAssertion(() =>
            Assert.That(Client.System<Content.Client._Starlight.Mechs.MechSystem>().GetPilotWeapon(), Is.EqualTo(ToClient(mech))));

        async Task<EntityUid> AssertSightFollowsSelection()
        {
            var selected = SEntMan.GetComponent<MechComponent>(mech).SelectedEquipment;
            Assert.That(selected, Is.Not.Null);

            await Client.WaitAssertion(() =>
            {
                var weapon = Client.System<Content.Client._Starlight.Mechs.MechSystem>().GetPilotWeapon();
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(weapon, Is.EqualTo(ToClient(selected!.Value)));
                    Assert.That(CEntMan.HasComponent<GunComponent>(weapon), Is.True);
                }
            });

            return selected!.Value;
        }
    }

    [Test]
    public async Task PilotCanNotFireHeldGun()
    {
        await SpawnTarget("MechGygaxFilled");
        var mech = STarget!.Value;
        EntityUid held = default;
        await RunTicks(5);

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<MechComponent>(mech);
            held = SEntMan.SpawnAttachedTo("WeaponPistolMk58", SEntMan.GetComponent<TransformComponent>(SPlayer).Coordinates);
            Server.System<GunSystem>()
                .SetBoltClosed(held, SEntMan.GetComponent<ChamberMagazineAmmoProviderComponent>(held), true);

            Assert.That(HandSys.TryPickup(SPlayer, held, checkActionBlocker: false, animate: false), Is.True);
            Assert.That(Server.System<VehicleSystem>().TryEnter(mech, SPlayer), Is.True);

            while (comp.SelectedEquipment != null)
            {
                Server.System<MechSystem>().CycleEquipment((mech, comp));
            }
        });
        await RunTicks(90);

        await Server.WaitAssertion(() =>
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(HandSys.IsHolding(SPlayer, held), Is.True);
                Assert.That(Server.System<GunSystem>().TryGetGun(SPlayer, out _), Is.False);
                Assert.That(ShootHeld(), Is.False);
            }
        });

        await Client.WaitAssertion(() =>
            Assert.That(Client.System<Content.Client._Starlight.Mechs.MechSystem>().GetPilotWeapon(), Is.EqualTo(ToClient(mech))));

        await Server.WaitAssertion(() => Assert.That(Server.System<VehicleSystem>().TryExit(mech), Is.True));
        await RunTicks(30);

        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.System<GunSystem>().TryGetGun(SPlayer, out var gun), Is.True);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(gun.Owner, Is.EqualTo(held));
                Assert.That(ShootHeld(), Is.True);
            }
        });

        bool ShootHeld()
        {
            var coords = SEntMan.GetComponent<TransformComponent>(mech).Coordinates.Offset(new Vector2(0f, 3f));
            return Server.System<GunSystem>()
                .AttemptShoot(SPlayer, (held, SEntMan.GetComponent<GunComponent>(held)), coords);
        }
    }

    [Test]
    public async Task PunchLungesMechWithoutCopyingItsSprite()
    {
        await SpawnTarget("MechGygaxFilled");
        var mech = STarget!.Value;
        await RunTicks(5);

        await Server.WaitAssertion(() => Assert.That(Server.System<VehicleSystem>().TryEnter(mech, SPlayer), Is.True));
        await RunTicks(5);

        await Client.WaitAssertion(() =>
        {
            var cMech = ToClient(mech);
            var melee = CEntMan.GetComponent<MeleeWeaponComponent>(cMech);
            var before = CEntMan.GetEntities().ToHashSet();

            Client.System<SharedMeleeWeaponSystem>()
                .DoLunge(CPlayer, cMech, melee.Angle, new Vector2(1f, 0f), melee.WideAnimation);

            var animations = Client.System<AnimationPlayerSystem>();
            var arc = CEntMan.GetEntities().Single(e => !before.Contains(e));
            using (Assert.EnterMultipleScope())
            {
                Assert.That(animations.HasRunningAnimation(cMech, "melee-lunge"), Is.True);
                Assert.That(animations.HasRunningAnimation(CPlayer, "melee-lunge"), Is.False);
                Assert.That(CEntMan.GetComponent<SpriteComponent>(arc).BaseRSI?.Path,
                    Is.Not.EqualTo(CEntMan.GetComponent<SpriteComponent>(cMech).BaseRSI?.Path));
            }
        });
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
