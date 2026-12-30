#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._Starlight.TacticalVisor;
using Content.Server.DeviceLinking.Systems;
using Content.Server.Power.Components;
using Content.Shared._Starlight.TacticalVisor;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Robust.Server.Player;
using Robust.Shared;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Starlight.Blackstar;

public sealed partial class BlackstarAirstrikeTest
{
    private EntityUid PoweredMachine(string prototype, int x)
    {
        var machine = SEntMan.SpawnAtPosition(prototype, Tile(x));
        var power = SComp<ApcPowerReceiverComponent>(machine);
        power.NeedsPower = false;
        power.Powered = true;
        return machine;
    }

    private EntityUid SpawnVisor(EntityUid? admin, string prototype)
    {
        var device = SEntMan.SpawnAtPosition(prototype, Tile(0));
        if (admin is { } console)
        {
            var coordinates = SComp<TransformComponent>(console).Coordinates;
            SEntMan.EventBus.RaiseLocalEvent(console, new InteractUsingEvent(_user, device, console, coordinates));
            Assert.That(SComp<TacticalVisorRegistrationComponent>(device).Console, Is.EqualTo(console));
        }
        return device;
    }

    private EntityUid EquipVisor(EntityUid? admin, int x, string prototype = "ClothingEyesTacticalVisorV2")
    {
        var device = SpawnVisor(admin, prototype);
        var wearer = SEntMan.SpawnAtPosition("MobHuman", Tile(0));
        Assert.That(Server.System<InventorySystem>().TryEquip(wearer, device, "eyes"), Is.True);
        Assert.That(Server.System<ItemToggleSystem>().TryActivate(device, wearer, predicted: false), Is.True);
        Server.System<SharedTransformSystem>().SetCoordinates(wearer, Tile(x));
        return device;
    }

    private void AssertVisorPositions(List<TacticalVisorReport> reports, int blue, int red)
    {
        Assert.That(reports.Single(r => r.UsesFireteams).Position, Is.EqualTo(Tile(blue).Position));
        Assert.That(reports.Single(r => !r.UsesFireteams).Position, Is.EqualTo(Tile(red).Position));
    }

    [Test]
    public async Task VisorFeedRequiresBothLinksAndOnlyReportsChargedWearersRegisteredOnThisNetwork()
    {
        await Server.WaitAssertion(() =>
        {
            CreatePlanet("BlackstarRadioAirstrike", new Box2(-8, -8, 92, 9));
            var admin = PoweredMachine("ComputerTacticalVisorAdministration", -1);
            var server = PoweredMachine("TacticalVisorServer", 3);
            var console = PoweredMachine("BlackstarFlareMap", 1);
            var blue = EquipVisor(admin, 80);
            var red = EquipVisor(admin, 81, "ClothingEyesTacticalVisor");
            EquipVisor(null, 82);
            SEntMan.SpawnAtPosition("MobHuman", Tile(83));
            SpawnVisor(admin, "ClothingEyesTacticalVisorV2");
            var otherAdmin = PoweredMachine("ComputerTacticalVisorAdministration", -2);
            EquipVisor(otherAdmin, 84);

            var link = Server.System<DeviceLinkSystem>();
            var visors = Server.System<TacticalVisorLinkSystem>();
            var reports = new List<TacticalVisorReport>();
            link.LinkDefaults(null, PoweredMachine("TacticalVisorServer", 5), otherAdmin);
            link.LinkDefaults(null, server, console);
            Assert.That(visors.CollectReports(console, reports), Is.False);
            Assert.That(reports, Is.Empty);

            link.LinkDefaults(null, server, admin);
            Assert.That(visors.CollectReports(console, reports), Is.True);
            AssertVisorPositions(reports, 80, 81);
            reports.Clear();
            var receiver = SComp<ApcPowerReceiverComponent>(server);
            receiver.Powered = false;
            Assert.That(visors.CollectReports(console, reports), Is.False);
            Assert.That(reports, Is.Empty);
            receiver.Powered = true;
            link.RemoveSinkFromSource(server, admin);
            Assert.That(visors.CollectReports(console, reports), Is.False);
            Assert.That(reports, Is.Empty);

            link.LinkDefaults(null, server, admin);
            var toggle = Server.System<ItemToggleSystem>();
            Assert.That(toggle.TryDeactivate(blue, predicted: false), Is.True);
            Assert.That(toggle.TryDeactivate(red, predicted: false), Is.True);
            Assert.That(visors.CollectReports(console, reports), Is.True);
            AssertVisorPositions(reports, 80, 81);
            reports.Clear();
            var cells = Server.System<PowerCellSystem>();
            Assert.That(cells.TryEjectBatteryFromSlot(red, out _), Is.True);
            Assert.That(visors.CollectReports(console, reports), Is.True);
            Assert.That(reports.Single().Position, Is.EqualTo(Tile(80).Position));
            reports.Clear();
            Assert.That(cells.TryGetBatteryFromSlot(blue, out var battery), Is.True);
            Server.System<SharedBatterySystem>().SetCharge(battery!.Value.AsNullable(), 0);
            Assert.That(visors.CollectReports(console, reports), Is.True);
            Assert.That(reports, Is.Empty);
            link.RemoveSinkFromSource(server, console);
            Assert.That(visors.CollectReports(console, reports), Is.False);
            Server.System<SharedMapSystem>().DeleteMap(_map);
        });
    }

    [Test]
    [PairConfig(nameof(PvsPair))]
    [EnsureCVar(Side.Server, typeof(CVars), nameof(CVars.NetPVS), true)]
    public async Task FlareMapReplicatesMovingTacticalVisorOutsidePvsUntilUnlinked()
    {
        var players = Server.ResolveDependency<IPlayerManager>();
        var session = players.Sessions.Single();
        var links = Server.System<DeviceLinkSystem>();
        EntityUid? previous = null;
        EntityUid server = default;
        EntityUid admin = default;
        EntityUid wearer = default;
        EntityUid red = default;
        NetEntity remote = default;
        NetEntity console = default;
        await Server.WaitAssertion(() =>
        {
            CreatePlanet("BlackstarRadioAirstrike", new Box2(-8, -8, 92, 9));
            previous = session.AttachedEntity;
            Assert.That(players.SetAttachedEntity(session, _user), Is.True);
            admin = PoweredMachine("ComputerTacticalVisorAdministration", -1);
            server = PoweredMachine("TacticalVisorServer", 3);
            var visor = EquipVisor(admin, 80);
            red = EquipVisor(admin, 82, "ClothingEyesTacticalVisor");
            Assert.That(Server.System<ItemToggleSystem>().TryDeactivate(red, predicted: false), Is.True);
            wearer = SComp<TransformComponent>(visor).ParentUid;
            remote = SEntMan.GetNetEntity(wearer);
            SEntMan.SpawnAtPosition("WallWood", Tile(79));
            SEntMan.SpawnAtPosition("MobHuman", Tile(81));
            links.LinkDefaults(null, server, admin);
            console = OpenFlareConsole();
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() =>
        {
            var scan = ReadFlareMap(console);
            Assert.That(scan.VisrOnline, Is.False);
            Assert.That(scan.Visors, Is.Empty);
        });
        await Server.WaitAssertion(() => links.LinkDefaults(null, server, SEntMan.GetEntity(console)));
        await RunSeconds(1.3f);
        await Client.WaitAssertion(() =>
        {
            var scan = ReadFlareMap(console);
            Assert.That(scan.VisrOnline, Is.True);
            AssertVisorPositions(scan.Visors, 80, 82);
            Assert.That(CEntMan.TryGetEntity(remote, out _), Is.False);
            Assert.That(scan.Structures.Any(s => s.Solid && s.Position == Tile(79).Position), Is.True);
            Assert.That(scan.Structures.Any(s => s.Position == Tile(81).Position), Is.False);
        });
        await Server.WaitAssertion(() => Server.System<SharedTransformSystem>().SetCoordinates(wearer, Tile(86)));
        await RunSeconds(1.3f);
        await Client.WaitAssertion(() => AssertVisorPositions(ReadFlareMap(console).Visors, 86, 82));
        await Server.WaitAssertion(() =>
            Assert.That(Server.System<PowerCellSystem>().TryEjectBatteryFromSlot(red, out _), Is.True));
        await RunSeconds(1.3f);
        await Client.WaitAssertion(() =>
            Assert.That(ReadFlareMap(console).Visors.Single().Position, Is.EqualTo(Tile(86).Position)));
        await Server.WaitAssertion(() => links.RemoveSinkFromSource(server, admin));
        await RunSeconds(1.3f);
        await Client.WaitAssertion(() =>
        {
            var scan = ReadFlareMap(console);
            Assert.That(scan.VisrOnline, Is.False);
            Assert.That(scan.Visors, Is.Empty);
        });
        await Server.WaitAssertion(() =>
        {
            players.SetAttachedEntity(session, previous);
            Server.System<SharedMapSystem>().DeleteMap(_map);
        });
    }
}
