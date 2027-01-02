#nullable enable
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Shared._Starlight.TacticalVisor;
using Content.Shared.Emp;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._Starlight.TacticalVisor;

public sealed class TacticalVisorEmpTest : GameTest
{
    private ItemToggleSystem Toggle => Server.System<ItemToggleSystem>();

    private TacticalVisorTrackerComponent Tracker(EntityUid wearer) => SComp<TacticalVisorTrackerComponent>(wearer);

    private (EntityUid Wearer, EntityUid Visor) Equip(EntityCoordinates at, string prototype = "ClothingEyesTacticalVisorV2")
    {
        var wearer = SEntMan.SpawnAtPosition("MobHuman", at);
        var visor = SEntMan.SpawnAtPosition(prototype, at);
        Assert.That(Server.System<InventorySystem>().TryEquip(wearer, visor, "eyes"), Is.True);
        Assert.That(Toggle.TryActivate(visor, wearer, predicted: false), Is.True);
        return (wearer, visor);
    }

    private void PairVisors(EntityUid user, EntityUid target)
    {
        var tool = SEntMan.SpawnAtPosition("Multitool", SComp<TransformComponent>(user).Coordinates);
        var point = SComp<TransformComponent>(target).Coordinates;
        SEntMan.EventBus.RaiseLocalEvent(target, new InteractUsingEvent(user, tool, target, point));
        Assert.That(Tracker(user).Contacts, Has.Length.EqualTo(2));
    }

    [Test]
    public async Task BlueVisorEmpLastsLongerAndManualRestartRestoresSquad()
    {
        var map = await Pair.CreateTestMap();
        EntityUid wearer = default;
        EntityUid blue = default;
        EntityUid peer = default;
        EntityUid red = default;
        await Server.WaitAssertion(() =>
        {
            (wearer, blue) = Equip(map.GridCoords);
            (peer, _) = Equip(map.GridCoords.Offset(Vector2.UnitX));
            PairVisors(wearer, peer);
            (_, red) = Equip(map.GridCoords.Offset(-Vector2.UnitX), "ClothingEyesTacticalVisor");
            var emp = Server.System<SharedEmpSystem>();
            var duration = TimeSpan.FromSeconds(2);
            Assert.That(emp.TryEmpEffects(red, 0, duration), Is.True);
            Assert.That(emp.TryEmpEffects(blue, 0, duration), Is.True);
            Assert.That(Toggle.IsActivated(blue), Is.False);
            Assert.That(Toggle.IsActivated(red), Is.False);
        });
        await RunSeconds(2.2f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<EmpDisabledComponent>(red), Is.False);
            Assert.That(SEntMan.HasComponent<EmpDisabledComponent>(blue), Is.True);
            Assert.That(SEntMan.HasComponent<TacticalVisorTrackerComponent>(wearer), Is.False);
            Assert.That(Tracker(peer).Contacts[0].Position, Is.Null);
            Assert.That(Toggle.TryActivate(blue, wearer, predicted: false), Is.False);
        });
        await RunSeconds(0.5f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Toggle.IsActivated(blue), Is.False);
            Assert.That(Toggle.TryActivate(blue, wearer, predicted: false), Is.True);
        });
        await RunSeconds(0.7f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Tracker(wearer).Contacts, Has.Length.EqualTo(2));
            Assert.That(Tracker(peer).Contacts[0].Position, Is.Not.Null);
            Server.System<SharedMapSystem>().DeleteMap(map.MapId);
        });
    }
}
