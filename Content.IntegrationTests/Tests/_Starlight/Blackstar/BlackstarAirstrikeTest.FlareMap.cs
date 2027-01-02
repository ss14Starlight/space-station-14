#nullable enable
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.DeviceLinking.Systems;
using Content.Shared._Starlight.Blackstar;
using Content.Shared._Starlight.Light.Components;
using Content.Shared._Starlight.Light.EntitySystems;
using Content.Shared.Charges.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Light.EntitySystems;
using Content.Shared.PowerCell;
using Robust.Server.Player;
using Robust.Shared;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Spawners;

namespace Content.IntegrationTests.Tests._Starlight.Blackstar;

public sealed partial class BlackstarAirstrikeTest
{
    // Reconnect after toggling PVS so a later test can't inherit stale visibility history.
    private static PoolSettings PvsPair => new() { Connected = true, Dirty = true };

    private const BlackstarFlareMapUiKey FlareKey = BlackstarFlareMapUiKey.Key;

    private NetEntity OpenFlareConsole(int x = 1)
    {
        var console = PoweredMachine("BlackstarFlareMap", x);
        Assert.That(SComp<TransformComponent>(console).Anchored, Is.True);
        Assert.That(SEntMan.HasComponent<LimitedChargesComponent>(console), Is.False);
        Assert.That(Server.System<SharedUserInterfaceSystem>().TryOpenUi(console, FlareKey, _user), Is.True);
        return SEntMan.GetNetEntity(console);
    }

    private BlackstarFlareMapState ReadFlareMap(NetEntity console)
    {
        var ui = Client.System<SharedUserInterfaceSystem>();
        Assert.That(ui.TryGetUiState<BlackstarFlareMapState>(CEntMan.GetEntity(console), FlareKey, out var state), Is.True);
        return state!;
    }

    private void RequestFlareStrike(NetEntity console, BlackstarFlareContact contact,
        BlackstarStrikeKind kind = BlackstarStrikeKind.Precision)
        => Client.System<SharedUserInterfaceSystem>().ClientSendUiMessage(CEntMan.GetEntity(console), FlareKey,
            new BlackstarFlareStrikeMessage(contact, kind));

    [Test]
    public async Task GreenFlareSignalsOnlyWhileLitOnTheGround()
    {
        await Client.WaitAssertion(() =>
        {
            foreach (var id in new[] { "BlackstarGreenFlare", "BlackstarFlareMarker" })
            {
                var proto = CProtoMan.Index<EntityPrototype>(id);
                Assert.That(proto.Abstract, Is.False);
                Assert.That(proto.HideSpawnMenu, Is.False);
                Assert.That(proto.Name, Does.Contain("green flare").IgnoreCase);
            }
        });

        var players = Server.ResolveDependency<IPlayerManager>();
        var session = players.Sessions.Single();
        EntityUid? previous = null;
        EntityUid flare = default;
        NetEntity console = default;
        BlackstarFlareContact contact = default;
        var hands = Server.System<SharedHandsSystem>();
        await Server.WaitAssertion(() =>
        {
            CreatePlanet();
            previous = session.AttachedEntity;
            Assert.That(players.SetAttachedEntity(session, _user), Is.True);
            Assert.That(hands.TryDrop(_user, _radio), Is.True);
            flare = SEntMan.SpawnAtPosition("BlackstarGreenFlare", Tile(-1));
            contact = new BlackstarFlareContact(SEntMan.GetNetEntity(flare), Tile(-1).Position);
            console = OpenFlareConsole();
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() => Assert.That(ReadFlareMap(console).Markers, Is.Empty));
        await Server.WaitAssertion(() =>
        {
            Assert.That(hands.TryPickup(_user, flare), Is.True);
            var light = SComp<ExpendableLightComponent>(flare);
            Assert.That(light.GlowDuration, Is.EqualTo(TimeSpan.FromSeconds(165)));
            Assert.That(light.FadeOutDuration, Is.EqualTo(TimeSpan.FromSeconds(15)));
            Assert.That(Server.System<SharedExpendableLightSystem>().TryActivate((flare, light), _user), Is.True);
            Assert.That(light.CurrentState, Is.EqualTo(ExpendableLightState.Lit));
        });
        await RunSeconds(1.3f);
        await Client.WaitAssertion(() => Assert.That(ReadFlareMap(console).Markers, Is.Empty));
        await Server.WaitAssertion(() => Assert.That(hands.TryDrop(_user, flare, Tile(-1)), Is.True));
        await RunSeconds(1.3f);
        await Client.WaitAssertion(() => Assert.That(ReadFlareMap(console).Markers.Single(), Is.EqualTo(contact)));
        await Server.WaitAssertion(() =>
        {
            var light = SComp<ExpendableLightComponent>(flare);
            light.StateStartTime -= light.GlowDuration;
        });
        await RunSeconds(1.3f);
        await Client.WaitAssertion(() => Assert.That(ReadFlareMap(console).Markers.Single(), Is.EqualTo(contact)));
        await Server.WaitAssertion(() =>
        {
            var light = SComp<ExpendableLightComponent>(flare);
            Assert.That(light.CurrentState, Is.EqualTo(ExpendableLightState.Fading));
            light.StateStartTime -= light.FadeOutDuration;
        });
        await RunSeconds(1.3f);
        await Client.WaitAssertion(() => Assert.That(ReadFlareMap(console).Markers, Is.Empty));
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<ExpendableLightComponent>(flare).CurrentState, Is.EqualTo(ExpendableLightState.Dead));
            players.SetAttachedEntity(session, previous);
            Server.System<SharedMapSystem>().DeleteMap(_map);
        });
    }

    [Test]
    [PairConfig(nameof(PvsPair))]
    [EnsureCVar(Side.Server, typeof(CVars), nameof(CVars.NetPVS), true)]
    public async Task FlareMapFindsOnlyLocalPlanetOutsidePvsAndConsumesOneSignal()
    {
        var players = Server.ResolveDependency<IPlayerManager>();
        var session = players.Sessions.Single();
        EntityUid? previous = null;
        MapId other = default;
        EntityUid marker = default;
        EntityUid wall = default;
        NetEntity console = default;
        NetEntity planet = default;
        BlackstarFlareContact contact = default;
        await Server.WaitAssertion(() =>
        {
            CreatePlanet();
            other = _map;
            SEntMan.SpawnAtPosition("BlackstarFlareMarker", Tile(5));

            CreatePlanet("BlackstarRadioAirstrike", new Box2(-4, -8, 106, 9));
            previous = session.AttachedEntity;
            Assert.That(players.SetAttachedEntity(session, _user), Is.True);
            planet = SEntMan.GetNetEntity(_planet);
            marker = SEntMan.SpawnAtPosition("BlackstarFlareMarker", Tile(96));
            Assert.That(SComp<TransformComponent>(marker).Anchored, Is.True);
            Assert.That(SComp<TimedDespawnComponent>(marker).Lifetime, Is.EqualTo(180f));
            contact = new BlackstarFlareContact(SEntMan.GetNetEntity(marker), Tile(96).Position);
            wall = SEntMan.SpawnAtPosition("WallWood", Tile(97));
            console = OpenFlareConsole();
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() =>
        {
            var state = ReadFlareMap(console);
            Assert.That(state.Planet, Is.EqualTo(planet));
            Assert.That(state.Origin, Is.EqualTo(Tile(1).Position));
            Assert.That(state.Markers.Single(), Is.EqualTo(contact));
            Assert.That(state.Structures, Does.Contain(new BlackstarMapStructure(Tile(97).Position, true)));
            Assert.That(state.Impacts, Is.Empty);
            Assert.That(CEntMan.TryGetEntity(contact.Id, out _), Is.False);
            RequestFlareStrike(console, contact);
            RequestFlareStrike(console, contact);
        });
        await RunSeconds(0.5f);
        await Server.WaitAssertion(() =>
        {
            var mission = Missions().Single();
            Assert.That(SComp<MetaDataComponent>(mission).EntityPrototype?.ID, Is.EqualTo("BlackstarAirstrike"));
            Assert.That(SEntMan.HasComponent<BlackstarRunComponent>(mission), Is.False);
            Assert.That(Server.System<SharedTransformSystem>().GetMapCoordinates(mission).Position, Is.EqualTo(contact.Position));
            Assert.That(SEntMan.EntityExists(marker), Is.True);
            Server.System<SharedUserInterfaceSystem>().CloseUi(SEntMan.GetEntity(console), FlareKey, _user);
            console = OpenFlareConsole(-1);
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() =>
        {
            Assert.That(ReadFlareMap(console).Markers, Is.Empty);
            Assert.That(ReadFlareMap(console).Structures, Does.Contain(new BlackstarMapStructure(Tile(97).Position, true)));
            RequestFlareStrike(console, contact);
        });
        await RunSeconds(4);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Missions(), Has.Length.EqualTo(1));
            Assert.That(SEntMan.EntityExists(marker), Is.True);
            Assert.That(SEntMan.EntityExists(wall), Is.True);
        });
        await RunSeconds(3.2f);
        await Client.WaitAssertion(() =>
        {
            var scan = ReadFlareMap(console);
            var impact = scan.Impacts.Single();
            Assert.That(impact.Position, Is.EqualTo(contact.Position));
            Assert.That(impact.Radius, Is.EqualTo(5.5f));
            Assert.That(scan.Structures.Any(s => s.Position == Tile(97).Position), Is.False);
        });
        await RunSeconds(4.5f);
        await Client.WaitAssertion(() => Assert.That(ReadFlareMap(console).Impacts, Is.Empty));
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(marker), Is.False);
            Assert.That(SEntMan.EntityExists(wall), Is.False);
            players.SetAttachedEntity(session, previous);
            Server.System<SharedMapSystem>().DeleteMap(_map);
            Server.System<SharedMapSystem>().DeleteMap(other);
        });
    }

    [Test]
    [PairConfig(nameof(PvsPair))]
    [EnsureCVar(Side.Server, typeof(CVars), nameof(CVars.NetPVS), true)]
    public async Task HandheldOverwatchKeepsVisrBeyondLinkRangeAndCallsPrecisionStrike()
    {
        var players = Server.ResolveDependency<IPlayerManager>();
        var session = players.Sessions.Single();
        var hands = Server.System<SharedHandsSystem>();
        var ui = Server.System<SharedUserInterfaceSystem>();
        EntityUid? previous = null;
        EntityUid handheld = default;
        NetEntity device = default;
        await Server.WaitAssertion(() =>
        {
            CreatePlanet("BlackstarRadioAirstrike", new Box2(-4, -8, 106, 9));
            previous = session.AttachedEntity;
            Assert.That(players.SetAttachedEntity(session, _user), Is.True);
            Assert.That(hands.TryDrop(_user, _radio), Is.True);
            var admin = PoweredMachine("ComputerTacticalVisorAdministration", -1);
            var server = PoweredMachine("TacticalVisorServer", 3);
            EquipVisor(admin, 80);
            SEntMan.SpawnAtPosition("BlackstarFlareMarker", Tile(96));
            handheld = SEntMan.SpawnAtPosition("BlackstarHandheldOverwatch", Tile(1));
            device = SEntMan.GetNetEntity(handheld);
            var links = Server.System<DeviceLinkSystem>();
            links.LinkDefaults(null, server, admin);
            links.LinkDefaults(null, server, handheld);
            Assert.That(hands.TryPickup(_user, handheld), Is.True);
            Assert.That(hands.TryUseItemInHand(_user), Is.True);
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() =>
        {
            var scan = ReadFlareMap(device);
            Assert.That(scan.VisrOnline, Is.True);
            Assert.That(scan.Markers.Single().Position, Is.EqualTo(Tile(96).Position));
        });
        await Server.WaitAssertion(() => Server.System<SharedTransformSystem>().SetCoordinates(_user, Tile(40)));
        await RunSeconds(1.3f);
        await Client.WaitAssertion(() =>
        {
            var scan = ReadFlareMap(device);
            Assert.That(scan.Origin, Is.EqualTo(Tile(40).Position));
            Assert.That(scan.VisrOnline, Is.True);
            Assert.That(scan.Visors.Single().Position, Is.EqualTo(Tile(80).Position));
            RequestFlareStrike(device, scan.Markers.Single());
        });
        await RunSeconds(0.5f);
        await Server.WaitAssertion(() =>
        {
            var mission = Missions().Single();
            Assert.That(SComp<MetaDataComponent>(mission).EntityPrototype?.ID, Is.EqualTo("BlackstarAirstrike"));
            Assert.That(Server.System<SharedTransformSystem>().GetMapCoordinates(mission).Position, Is.EqualTo(Tile(96).Position));
            Assert.That(hands.TryDrop(_user, handheld), Is.True);
            Assert.That(ui.IsUiOpen(handheld, FlareKey, _user), Is.False);
            Assert.That(hands.TryPickup(_user, handheld), Is.True);
            Assert.That(hands.TryUseItemInHand(_user), Is.True);
            Assert.That(ui.IsUiOpen(handheld, FlareKey, _user), Is.True);
            Assert.That(Server.System<PowerCellSystem>().TryEjectBatteryFromSlot(handheld, out _), Is.True);
        });
        await RunSeconds(1.3f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(ui.IsUiOpen(handheld, FlareKey, _user), Is.False);
            players.SetAttachedEntity(session, previous);
            Server.System<SharedMapSystem>().DeleteMap(_map);
        });
    }

    [Test]
    public async Task OverwatchKeepsRejectedSignalsAndAllowsOneCarpetRunAlongTheConfiguredApproach()
    {
        var players = Server.ResolveDependency<IPlayerManager>();
        var session = players.Sessions.Single();
        EntityUid? previous = null;
        NetEntity console = default;
        await Server.WaitAssertion(() =>
        {
            CreatePlanet("BlackstarRadioAirstrike", new Box2(-14, -21, 56, 22));
            previous = session.AttachedEntity;
            Assert.That(players.SetAttachedEntity(session, _user), Is.True);
            foreach (var x in new[] { 20, 32, 8 })
                SEntMan.SpawnAtPosition("BlackstarFlareMarker", Tile(x));
            console = OpenFlareConsole();
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() =>
        {
            var scan = ReadFlareMap(console);
            RequestFlareStrike(console, scan.Markers.Single(m => m.Position == Tile(20).Position));
            RequestFlareStrike(console, scan.Markers.Single(m => m.Position == Tile(8).Position), BlackstarStrikeKind.Moab);
        });
        await RunSeconds(0.5f);
        await Server.WaitAssertion(() => Assert.That(Missions(), Has.Length.EqualTo(1)));
        await Client.WaitAssertion(() =>
        {
            var scan = ReadFlareMap(console);
            Assert.That(scan.Markers, Has.Count.EqualTo(2));
            Assert.That(scan.Support.MoabsRemaining, Is.EqualTo(2));
            Assert.That(scan.Support.MoabReadyAt, Is.LessThanOrEqualTo(CGameTiming.CurTime));
            Assert.That(scan.Support.CarpetsRemaining, Is.EqualTo(1));
            RequestFlareStrike(console, scan.Markers.Single(m => m.Position == Tile(32).Position), BlackstarStrikeKind.Carpet);
            RequestFlareStrike(console, scan.Markers.Single(m => m.Position == Tile(8).Position));
        });
        await RunSeconds(1.3f);
        await Server.WaitAssertion(() =>
        {
            var missions = Missions();
            Assert.That(missions, Has.Length.EqualTo(2));
            var run = missions.Single(uid => SEntMan.HasComponent<BlackstarRunComponent>(uid));
            Assert.That(SComp<BlackstarRunComponent>(run).BombOffsets, Has.Length.EqualTo(12));
            Assert.That(SComp<BlackstarAirstrikeComponent>(run).Heading, Is.EqualTo(Direction.SouthWest.ToVec()));
            foreach (var uid in missions)
                SDeleteNow(uid);
        });
        await Client.WaitAssertion(() =>
        {
            var scan = ReadFlareMap(console);
            Assert.That(scan.Support.CarpetsRemaining, Is.Zero);
            Assert.That(scan.Markers.Single().Position, Is.EqualTo(Tile(8).Position));
            RequestFlareStrike(console, scan.Markers.Single(), BlackstarStrikeKind.Carpet);
            RequestFlareStrike(console, scan.Markers.Single());
        });
        await RunSeconds(0.5f);
        await Client.WaitAssertion(() => Assert.That(ReadFlareMap(console).Markers, Has.Count.EqualTo(1)));
        await Server.WaitAssertion(() =>
        {
            Assert.That(Missions(), Is.Empty);
            players.SetAttachedEntity(session, previous);
            Server.System<SharedMapSystem>().DeleteMap(_map);
        });
    }

    [Test]
    public async Task OverwatchStockAndIndependentCooldownsSurviveReopening()
    {
        var players = Server.ResolveDependency<IPlayerManager>();
        var session = players.Sessions.Single();
        EntityUid? previous = null;
        NetEntity console = default;
        await Server.WaitAssertion(() =>
        {
            CreatePlanet();
            previous = session.AttachedEntity;
            Assert.That(players.SetAttachedEntity(session, _user), Is.True);
            for (var x = 8; x <= 20; x += 3)
                SEntMan.SpawnAtPosition("BlackstarFlareMarker", Tile(x));
            console = OpenFlareConsole();
        });
        await RunUntilSynced();

        async Task Request(BlackstarStrikeKind kind, bool accepted)
        {
            await Client.WaitAssertion(() => RequestFlareStrike(console, ReadFlareMap(console).Markers.First(), kind));
            await RunSeconds(0.35f);
            await Server.WaitAssertion(() =>
            {
                if (!accepted)
                {
                    Assert.That(Missions(), Is.Empty);
                    return;
                }

                // Clear sector capacity to isolate the terminal's limits from the planet's.
                SDeleteNow(Missions().Single());
            });
        }

        await Request(BlackstarStrikeKind.Moab, true);
        await Server.WaitAssertion(() =>
        {
            var uid = SEntMan.GetEntity(console);
            var ui = Server.System<SharedUserInterfaceSystem>();
            ui.CloseUi(uid, FlareKey, _user);
            Assert.That(ui.TryOpenUi(uid, FlareKey, _user), Is.True);
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() =>
        {
            var support = ReadFlareMap(console).Support;
            Assert.That(support.MoabsRemaining, Is.EqualTo(1));
            Assert.That((support.MoabReadyAt - CGameTiming.CurTime).TotalSeconds, Is.InRange(298, 300));
        });
        await Request(BlackstarStrikeKind.Moab, false);
        await Request(BlackstarStrikeKind.Precision, true);
        await Client.WaitAssertion(() =>
        {
            var support = ReadFlareMap(console).Support;
            Assert.That((support.PrecisionReadyAt - CGameTiming.CurTime).TotalSeconds, Is.InRange(209, 210));
        });
        await Request(BlackstarStrikeKind.Precision, false);
        await Server.WaitAssertion(() =>
        {
            var terminal = SComp<BlackstarFlareMapComponent>(SEntMan.GetEntity(console));
            terminal.MoabReadyAt = terminal.PrecisionReadyAt = SGameTiming.CurTime;
        });
        await Request(BlackstarStrikeKind.Precision, true);
        await Request(BlackstarStrikeKind.Moab, true);
        await Server.WaitAssertion(() => SComp<BlackstarFlareMapComponent>(SEntMan.GetEntity(console)).MoabReadyAt = SGameTiming.CurTime);
        await Request(BlackstarStrikeKind.Moab, false);
        await Client.WaitAssertion(() =>
        {
            var scan = ReadFlareMap(console);
            Assert.That(scan.Support.MoabsRemaining, Is.Zero);
            Assert.That(scan.Markers, Has.Count.EqualTo(1));
        });
        await Server.WaitAssertion(() =>
        {
            players.SetAttachedEntity(session, previous);
            Server.System<SharedMapSystem>().DeleteMap(_map);
        });
    }

    [Test]
    public async Task FlareMapRechecksContactAndSkyThenReservesSectorUntilMoabImpact()
    {
        var players = Server.ResolveDependency<IPlayerManager>();
        var session = players.Sessions.Single();
        EntityUid? previous = null;
        NetEntity console = default;
        BlackstarFlareContact contact = default;
        EntityUid marker = default;
        EntityUid wall = default;
        var roofs = Server.System<SharedRoofSystem>();
        var target = new Vector2i(64, 0);
        await Server.WaitAssertion(() =>
        {
            CreatePlanet("BlackstarRadioAirstrike", new Box2(-4, -20, 85, 21));
            roofs.SetRoof(_planet, Vector2i.Zero, true);
            roofs.SetRoof(_planet, new Vector2i(1, 0), true);
            previous = session.AttachedEntity;
            Assert.That(players.SetAttachedEntity(session, _user), Is.True);
            console = OpenFlareConsole();
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() => Assert.That(ReadFlareMap(console).Markers, Is.Empty));
        await Server.WaitAssertion(() =>
        {
            marker = SEntMan.SpawnAtPosition("BlackstarFlareMarker", Tile(target.X));
            wall = SEntMan.SpawnAtPosition("WallWood", Tile(target.X + 1));
        });
        await RunSeconds(1.3f);
        await Client.WaitAssertion(() =>
        {
            contact = ReadFlareMap(console).Markers.Single();
            RequestFlareStrike(console, contact with { Position = contact.Position - Vector2.UnitX }, BlackstarStrikeKind.Moab);
        });
        await RunSeconds(0.4f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Missions(), Is.Empty);
            roofs.SetRoof(_planet, target, true);
        });
        await Client.WaitAssertion(() => RequestFlareStrike(console, contact, BlackstarStrikeKind.Moab));
        await RunSeconds(0.4f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Missions(), Is.Empty);
            roofs.SetRoof(_planet, target, false);
            SEntMan.SpawnAtPosition("BlackstarFlareMarker", Tile(16));
        });
        await RunSeconds(1.3f);
        await Client.WaitAssertion(() =>
        {
            var scan = ReadFlareMap(console);
            Assert.That(scan.Markers, Does.Contain(contact));
            RequestFlareStrike(console, contact, BlackstarStrikeKind.Moab);
            RequestFlareStrike(console, scan.Markers.Single(m => m.Position == Tile(16).Position));
        });
        await RunSeconds(0.5f);
        await Client.WaitAssertion(() =>
            Assert.That(ReadFlareMap(console).Markers.Single().Position, Is.EqualTo(Tile(16).Position)));
        await Server.WaitAssertion(() =>
        {
            var mission = Missions().Single();
            var strike = SComp<BlackstarAirstrikeComponent>(mission);
            Assert.That(SComp<MetaDataComponent>(mission).EntityPrototype?.ID, Is.EqualTo("BlackstarMOAB"));
            Assert.That(SEntMan.HasComponent<BlackstarRunComponent>(mission), Is.False);
            Assert.That(strike.Warning, Is.EqualTo(TimeSpan.FromSeconds(12)));
            Assert.That(strike.FallTime, Is.EqualTo(TimeSpan.FromSeconds(4.2)));
            AssertShadowFirstDrop(strike);
            Assert.That(strike.Radius, Is.EqualTo(16));
            Assert.That(strike.MaxConcurrent, Is.EqualTo(1));
            Assert.That((strike.ImpactTime - SGameTiming.CurTime).TotalSeconds, Is.InRange(11.3, 12.0));
            Assert.That(Server.System<SharedTransformSystem>().GetMapCoordinates(mission).Position, Is.EqualTo(contact.Position));
            Server.System<SharedTransformSystem>().SetCoordinates(_user, Tile(7));
        });
        await RunSeconds(0.5f);
        await Server.WaitAssertion(() =>
            Assert.That(Server.System<SharedUserInterfaceSystem>().IsUiOpen(SEntMan.GetEntity(console), FlareKey, _user), Is.False));
        await RunSeconds(10.5f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(marker), Is.True);
            Assert.That(SEntMan.EntityExists(wall), Is.True);
        });
        await RunSeconds(1.5f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(marker), Is.False);
            Assert.That(SEntMan.EntityExists(wall), Is.False);
            players.SetAttachedEntity(session, previous);
            Server.System<SharedMapSystem>().DeleteMap(_map);
        });
    }
}
