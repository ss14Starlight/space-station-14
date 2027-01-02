#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client._Starlight.Blackstar;
using Content.IntegrationTests.Fixtures;
using Content.Server.Parallax;
using Content.Shared._Starlight.Blackstar;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Charges.Systems;
using Content.Shared.Damage.Systems;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Light.EntitySystems;
using Content.Shared.Movement.Components;
using Content.Shared.Parallax.Biomes;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Telephone;
using Robust.Server.Player;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Starlight.Blackstar;

public sealed partial class BlackstarAirstrikeTest : GameTest
{
    private static readonly ProtoId<BiomeTemplatePrototype> Desert = "LowDesert";

    private EntityUid _planet;
    private MapId _map;
    private EntityUid _user;
    private EntityUid _radio;

    private EntityCoordinates Tile(int x, int y = 0) => new(_planet, new Vector2(x + 0.5f, y + 0.5f));

    private BlackstarSupportRadioComponent Radio => SComp<BlackstarSupportRadioComponent>(_radio);
    private int Charges => Server.System<SharedChargesSystem>().GetCurrentCharges(_radio);

    private float Damage(EntityUid uid) => SEntMan.EntityExists(uid)
        ? Server.System<DamageableSystem>().GetTotalDamage(uid).Float()
        : float.PositiveInfinity;

    private void CreatePlanet()
        => CreatePlanet("BlackstarRadioAirstrike");

    private void CreatePlanet(string prototype, Box2? bounds = null)
    {
        _planet = Server.System<SharedMapSystem>().CreateMap(out _map);
        var biome = Server.System<BiomeSystem>();
        biome.EnsurePlanet(_planet, SProtoMan.Index(Desert), 7412);
        biome.ReserveTiles(_planet, bounds ?? new Box2(-8, -9, 22, 10), []);
        biome.SetEnabled(_planet, false);
        _user = SEntMan.SpawnAtPosition("MobHuman", Tile(0));
        _radio = SEntMan.SpawnAtPosition(prototype, Tile(0));
        Assert.That(Radio.ActionEntity, Is.Null);
        Assert.That(Server.System<SharedHandsSystem>().TryPickup(_user, _radio), Is.True);
        Assert.That(Radio.ActionEntity, Is.Not.Null);
    }

    private EntityUid[] Missions()
    {
        var missions = new List<EntityUid>();
        var query = SEntMan.AllEntityQueryEnumerator<BlackstarAirstrikeComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == _map)
                missions.Add(uid);
        }

        return missions.ToArray();
    }

    private void Designate(int x, int y = 0)
    {
        var actions = Server.System<SharedActionsSystem>();
        var action = Radio.ActionEntity!.Value;
        var ev = (BlackstarAirstrikeActionEvent) actions.GetEvent(action)!;
        ev.Target = Tile(x, y);
        actions.PerformAction(_user, SEntity<ActionComponent>(action), ev);
    }

    [Test]
    public async Task CameraRequiresAHeldRadioAndRestoresZoomOnCancel()
    {
        var players = Server.ResolveDependency<IPlayerManager>();
        var session = players.Sessions.Single();
        EntityUid? previous = null;
        NetEntity held = default;
        NetEntity loose = default;
        Vector2 Zoom() => SComp<ContentEyeComponent>(_user).TargetZoom;
        await Server.WaitAssertion(() =>
        {
            CreatePlanet();
            previous = session.AttachedEntity;
            Assert.That(players.SetAttachedEntity(session, _user), Is.True);
            held = SEntMan.GetNetEntity(_radio);
            loose = SEntMan.GetNetEntity(SEntMan.SpawnAtPosition("BlackstarRadioCarpetBombing", Tile(1)));
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() => CEntMan.RaisePredictiveEvent(new BlackstarAimEvent(loose)));
        await RunSeconds(0.4f);
        await Server.WaitAssertion(() => Assert.That(Zoom(), Is.EqualTo(Vector2.One)));
        await Client.WaitAssertion(() => CEntMan.RaisePredictiveEvent(new BlackstarAimEvent(held)));
        await RunSeconds(0.4f);
        await Server.WaitAssertion(() => Assert.That(Zoom(), Is.EqualTo(new Vector2(1.65f))));
        await Client.WaitAssertion(() => CEntMan.RaisePredictiveEvent(new BlackstarAimEvent(null)));
        await RunSeconds(0.4f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Zoom(), Is.EqualTo(Vector2.One));
            Assert.That(SEntMan.HasComponent<BlackstarSpotterComponent>(_user), Is.False);
            players.SetAttachedEntity(session, previous);
            Server.System<SharedMapSystem>().DeleteMap(_map);
        });
    }

    [Test]
    public async Task ValidatesPlanetSightRoofAndExterior()
    {
        await Server.WaitAssertion(() =>
        {
            CreatePlanet();
            var targeting = Server.System<BlackstarTargetingSystem>();
            var roofs = Server.System<SharedRoofSystem>();
            var maps = Server.System<SharedMapSystem>();
            var grid = SComp<MapGridComponent>(_planet);

            string? Error(int x) => targeting.GetTargetError(_user, new MapCoordinates(Tile(x).Position, _map), Radio, out _);

            SEntMan.SpawnAtPosition("MobHuman", Tile(8));
            Assert.That(Error(8), Is.Null);
            Assert.That(targeting.CanImpact(_planet, new MapCoordinates(Tile(8).Position, _map)), Is.True);
            Assert.That(Error(18), Is.Null);
            Assert.That(Error(19), Is.EqualTo("blackstar-radio-range"));
            Assert.That(targeting.GetTargetError(_user, MapCoordinates.Nullspace, Radio, out _), Is.EqualTo("blackstar-radio-planet"));
            Assert.That(targeting.GetTargetError(_user, new MapCoordinates(float.NaN, 0, _map), Radio, out _), Is.Not.Null);
            maps.SetTile(_planet, grid, new Vector2i(3, 0), Robust.Shared.Map.Tile.Empty);
            Assert.That(Error(3), Is.EqualTo("blackstar-radio-surface"));
            roofs.SetRoof(_planet, Vector2i.Zero, true);
            Assert.That(Error(8), Is.EqualTo("blackstar-radio-sky"));
            roofs.SetRoof(_planet, Vector2i.Zero, false);
            SEntMan.SpawnAtPosition("WallWood", Tile(7));
            Assert.That(Error(8), Is.EqualTo("blackstar-radio-sight"));
            Assert.That(targeting.GetTargetError(_user, new MapCoordinates(Tile(7).Position, _map), Radio, out var hit), Is.Null);
            Assert.That(hit.Impact.Position, Is.EqualTo(Tile(6).Position));
            Assert.That(hit.Heading, Is.EqualTo(Vector2.Normalize(new Vector2(-1, -1))));

            var diagonal = new MapCoordinates(Tile(5, 5).Position, _map);
            Assert.That(targeting.GetTargetError(_user, diagonal, Radio, out var open), Is.Null);
            Assert.That(open.Heading, Is.EqualTo(hit.Heading));
            Assert.That(open.Heading.Length(), Is.EqualTo(1f).Within(0.001f));
            Assert.That(open.Impact, Is.EqualTo(diagonal));

            var otherGrid = maps.CreateGridEntity(_map);
            maps.SetTile(otherGrid, otherGrid, new Vector2i(2, 0), maps.GetTileRef(_planet, grid, Vector2i.Zero).Tile);
            Assert.That(Error(2), Is.EqualTo("blackstar-radio-surface"));
            maps.DeleteMap(_map);
        });
    }

    [Test]
    public async Task TransmissionRechecksSkyAndCostsNothingOnDrop()
    {
        await Server.WaitAssertion(() =>
        {
            CreatePlanet();
            Designate(9);
            Assert.That(Radio.Transmission, Is.Not.Null);
            var hands = Server.System<SharedHandsSystem>();
            Assert.That(hands.TryDrop(_user, _radio), Is.True);
            Assert.That(Radio.Transmission, Is.Null);
            Assert.That(hands.TryPickup(_user, _radio), Is.True);
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Charges, Is.EqualTo(3));
            Assert.That(Missions(), Is.Empty);
            Designate(9);
            Assert.That(Radio.Transmission, Is.Not.Null);
            Server.System<SharedRoofSystem>().SetRoof(_planet, Vector2i.Zero, true);
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Charges, Is.EqualTo(3));
            Assert.That(Radio.ReadyAt, Is.LessThanOrEqualTo(SGameTiming.CurTime));
            Assert.That(Missions(), Is.Empty);
            Server.System<SharedMapSystem>().DeleteMap(_map);
        });
    }

    [Test]
    public async Task NetworkedCallLocksOnceAndBreachesWoodAfterWarning()
    {
        EntityUid? previous = null;
        EntityUid wall = default;
        NetEntity action = default;
        NetEntity mission = default;
        NetCoordinates target = default;
        var players = Server.ResolveDependency<IPlayerManager>();
        var session = players.Sessions.Single();
        await Server.WaitAssertion(() =>
        {
            CreatePlanet();
            previous = session.AttachedEntity;
            Assert.That(players.SetAttachedEntity(session, _user), Is.True);
            wall = SEntMan.SpawnAtPosition("WallWood", Tile(10));
            action = SEntMan.GetNetEntity(Radio.ActionEntity!.Value);
            target = SEntMan.GetNetCoordinates(Tile(10));
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() =>
        {
            var clientAction = CEntMan.GetEntity(action);
            Assert.That(Client.System<SharedActionsSystem>().GetEvent(clientAction), Is.TypeOf<BlackstarAirstrikeActionEvent>());
            CEntMan.RaisePredictiveEvent(new RequestPerformActionEvent(action, target));
            CEntMan.RaisePredictiveEvent(new RequestPerformActionEvent(action, target));
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Charges, Is.EqualTo(2));
            var uid = Missions().Single();
            mission = SEntMan.GetNetEntity(uid);
            var strike = SComp<BlackstarAirstrikeComponent>(uid);
            Assert.That((strike.ImpactTime - SGameTiming.CurTime).TotalSeconds, Is.InRange(5.3, 6.0));
            Assert.That(Server.System<SharedTransformSystem>().GetMapCoordinates(uid).Position, Is.EqualTo(Tile(9).Position));
            var hands = Server.System<SharedHandsSystem>();
            Assert.That(hands.TryDrop(_user, _radio), Is.True);
            Assert.That(hands.TryPickup(_user, _radio), Is.True);
            Designate(5);
            Assert.That(Radio.Transmission, Is.Null);
            Assert.That(Radio.ReadyAt, Is.GreaterThan(SGameTiming.CurTime));
            SDeleteNow(_radio);
            players.SetAttachedEntity(session, previous);
        });
        await RunSeconds(4);
        await Server.WaitAssertion(() => Assert.That(players.SetAttachedEntity(session, _user), Is.True));
        await RunSeconds(1);
        await Client.WaitAssertion(() =>
        {
            var uid = CEntMan.GetEntity(mission);
            var strike = CComp<BlackstarAirstrikeComponent>(uid);
            Assert.That(strike.Heading, Is.EqualTo(Vector2.Normalize(new Vector2(-1, -1))));
            var release = strike.ImpactTime - strike.FallTime;
            var pass = BlackstarTargetingSystem.OverheadTime(strike);
            var plane = strike.Heading * strike.Speed * (float) (release - pass).TotalSeconds;
            var offset = BlackstarTargetingSystem.BombPath(strike, 0);
            Assert.That(Vector2.Distance(plane, offset), Is.LessThan(0.001f));
            var initial = BlackstarTargetingSystem.BombPath(strike, 0.001f) - offset;
            var speed = initial.Length() / (float) strike.FallTime.TotalSeconds * 1000;
            Assert.That(speed, Is.EqualTo(strike.Speed).Within(0.03f));
            for (var i = 1; i <= 20; i++)
            {
                var next = BlackstarTargetingSystem.BombPath(strike, i / 20f);
                Assert.That(Vector2.Distance(Vector2.Normalize(next - offset), strike.Heading), Is.LessThan(0.001f));
                offset = next;
            }

            Assert.That(offset, Is.EqualTo(Vector2.Zero));

            Assert.That(strike.BombScale, Is.EqualTo(1.15f));
            AssertShadowFirstDrop(strike);

            Assert.That(CGameTiming.CurTime, Is.GreaterThan(BlackstarTargetingSystem.OverheadTime(strike)));
            Assert.That(CGameTiming.CurTime, Is.LessThan(strike.ImpactTime));
            Assert.That(Client.System<SharedTransformSystem>().GetMapCoordinates(uid).Position, Is.EqualTo(Tile(9).Position));
        });
        await Server.WaitAssertion(() => Assert.That(SEntMan.EntityExists(wall), Is.True));
        await RunSeconds(3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(wall), Is.False);
            Assert.That(Missions(), Is.Empty);
            players.SetAttachedEntity(session, previous);
            Server.System<SharedMapSystem>().DeleteMap(_map);
        });
    }

    private static void AssertShadowFirstDrop(BlackstarAirstrikeComponent strike)
    {
        (float Progress, Vector2 Offset)? Visible(float remaining)
            => BlackstarAirstrikeOverlay.VisibleBomb(strike, remaining,
                BlackstarTargetingSystem.BombPath(strike, 1 - remaining / (float) strike.FallTime.TotalSeconds));

        Assert.That(Visible(0.35f), Is.Null);
        var start = Visible(0.34f)!.Value;
        var halfway = Visible(0.17f)!.Value;
        var impact = Visible(0)!.Value;
        Assert.That(start.Progress, Is.EqualTo(0f).Within(0.001f));
        Assert.That(Vector2.Distance(start.Offset, halfway.Offset), Is.LessThan(halfway.Offset.Length()));
        Assert.That(impact.Progress, Is.EqualTo(1f));
        Assert.That(impact.Offset, Is.EqualTo(Vector2.Zero));
    }

    [Test]
    public async Task MapPausePreservesWarningAndFalloffIsLocal()
    {
        var observers = new EntityUid[6];
        var maps = Server.System<SharedMapSystem>();
        await Server.WaitAssertion(() =>
        {
            CreatePlanet();
            Designate(9);
            for (var i = 0; i < observers.Length; i++)
                observers[i] = SEntMan.SpawnAtPosition("MobHuman", Tile(9, i + 2));
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() => maps.SetPaused(_map, true));
        await RunSeconds(7);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<BlackstarAirstrikeComponent>(Missions().Single()).Resolved, Is.False);
            maps.SetPaused(_map, false);
        });
        await RunSeconds(5);
        await Server.WaitAssertion(() =>
            Assert.That(SComp<BlackstarAirstrikeComponent>(Missions().Single()).Resolved, Is.False));
        await RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            var totals = observers.Select(Damage).ToArray();
            Assert.That(totals[0], Is.GreaterThan(totals[2]));
            Assert.That(totals[2], Is.GreaterThan(0));
            Assert.That(totals[5], Is.Zero);
            maps.DeleteMap(_map);
        });
    }

    [Test]
    public async Task MapLimitRejectsThirdTransmissionWithoutCharging()
    {
        await Server.WaitAssertion(CreatePlanet);
        for (var i = 0; i < 3; i++)
        {
            await Server.WaitAssertion(() =>
            {
                if (i > 0)
                {
                    var hands = Server.System<SharedHandsSystem>();
                    Assert.That(hands.TryDrop(_user, _radio), Is.True);
                    _radio = SEntMan.SpawnAtPosition("BlackstarRadioAirstrike", Tile(0));
                    Assert.That(hands.TryPickup(_user, _radio), Is.True);
                }

                Designate(8 + i);
            });
            await RunSeconds(2);
        }

        await Server.WaitAssertion(() =>
        {
            Assert.That(Missions(), Has.Length.EqualTo(2));
            Assert.That(Charges, Is.EqualTo(3));
            Assert.That(Radio.ReadyAt, Is.LessThanOrEqualTo(SGameTiming.CurTime));
            Server.System<SharedMapSystem>().DeleteMap(_map);
        });
    }

    [Test]
    public async Task MapRemovalCleansPendingStrikeAndBackpackRemainsStorage()
    {
        await Server.WaitAssertion(() =>
        {
            CreatePlanet();
            var pack = SEntMan.SpawnAtPosition("ClothingBackpackRadioBlackstar", Tile(1));
            Assert.That(SEntMan.HasComponent<TelephoneComponent>(pack), Is.True);
            Assert.That(SEntMan.HasComponent<StorageComponent>(pack), Is.True);
            Assert.That(SEntMan.HasComponent<BlackstarSupportRadioComponent>(pack), Is.False);
            var spare = SEntMan.SpawnAtPosition("BlackstarRadioAirstrike", Tile(1));
            Assert.That(Server.System<SharedStorageSystem>().Insert(pack, spare, out _), Is.True);
            Designate(9);
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            var mission = Missions().Single();
            Server.System<SharedMapSystem>().DeleteMap(_map);
            Assert.That(SEntMan.EntityExists(mission), Is.False);
        });
        await RunSeconds(7);
    }
}
