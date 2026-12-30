#nullable enable
using System.Linq;
using System.Numerics;
using Content.Client.Actions;
using Content.Shared._Starlight.Blackstar;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Light.EntitySystems;
using Robust.Client.UserInterface;
using Robust.Server.Player;
using Robust.Shared.GameObjects;
using Robust.Shared.Input.Binding;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Starlight.Blackstar;

public sealed partial class BlackstarAirstrikeTest
{
    private void CreateCarpetPlanet()
        => CreatePlanet("BlackstarRadioCarpetBombing", new Box2(-12, -20, 32, 20));

    [Test]
    public async Task CarpetWheelConfirmsTheDisplayedDirection()
    {
        var players = Server.ResolveDependency<IPlayerManager>();
        var session = players.Sessions.Single();
        EntityUid? previous = null;
        NetEntity radio = default;
        NetEntity action = default;
        NetCoordinates center = default;
        await Server.WaitAssertion(() =>
        {
            CreateCarpetPlanet();
            previous = session.AttachedEntity;
            Assert.That(players.SetAttachedEntity(session, _user), Is.True);
            radio = SEntMan.GetNetEntity(_radio);
            action = SEntMan.GetNetEntity(Radio.ActionEntity!.Value);
            center = SEntMan.GetNetCoordinates(Tile(8));
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() =>
        {
            var network = Client.ResolveDependency<IEntityNetworkManager>();
            network.SendSystemNetworkMessage(new BlackstarAimEvent(radio));
            network.SendSystemNetworkMessage(new RequestPerformActionEvent(action, center));
        });
        await RunSeconds(0.35f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Radio.RunCenter, Is.Not.Null);
            Assert.That(Radio.Transmission, Is.Null);
            Assert.That(Charges, Is.EqualTo(3));
        });
        await Client.WaitAssertion(() => Client.ResolveDependency<IEntityNetworkManager>().SendSystemNetworkMessage(new BlackstarAimEvent(null)));
        await RunSeconds(0.35f);
        await Server.WaitAssertion(() => Assert.That(Radio.RunCenter, Is.Null));
        await Client.WaitAssertion(() =>
        {
            var network = Client.ResolveDependency<IEntityNetworkManager>();
            network.SendSystemNetworkMessage(new BlackstarAimEvent(radio));
            var uid = CEntMan.GetEntity(action);
            var component = CComp<ActionComponent>(uid);
            var user = component.AttachedEntity!.Value;
            bool ClickCenter()
            {
                var input = new PointerInputCmdHandler.PointerInputCmdArgs(null, CEntMan.GetCoordinates(center),
                    default, default, default, null!);
                var attempt = new ActionTargetAttemptEvent(input, CEntity<ActionsComponent>(user), component);
                CEntMan.EventBus.RaiseLocalEvent(uid, ref attempt);
                Assert.That(attempt.Handled, Is.True);
                return attempt.FoundTarget;
            }

            Assert.That(ClickCenter(), Is.False);
            var viewport = Client.ResolveDependency<IUserInterfaceManager>().MainViewport;
            var wheel = new GUIMouseWheelEventArgs(Vector2.UnitY, viewport, default, default, default, default);
            Client.System<Content.Client._Starlight.Blackstar.BlackstarAirstrikeSystem>().OnRunWheel(wheel);
            Assert.That(wheel.Handled, Is.True);
            Assert.That(ClickCenter(), Is.True);
            network.SendSystemNetworkMessage(new BlackstarAimEvent(null));
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            var mission = Missions().Single();
            Assert.That(SComp<BlackstarAirstrikeComponent>(mission).Heading, Is.EqualTo(Vector2.Normalize(Vector2.One)));
            Assert.That(Server.System<SharedTransformSystem>().GetMapCoordinates(mission).Position, Is.EqualTo(Tile(8).Position));
            Assert.That(Charges, Is.EqualTo(2));
            players.SetAttachedEntity(session, previous);
            Server.System<SharedMapSystem>().DeleteMap(_map);
        });
    }

    [Test]
    public async Task CarpetBombsReleaseInPairsAndSweepForwardAfterWarning()
    {
        var players = Server.ResolveDependency<IPlayerManager>();
        var session = players.Sessions.Single();
        EntityUid? previous = null;
        BlackstarRunComponent run = default!;
        NetEntity synchronized = default;
        var row = new EntityUid[12];
        var expectedOffsets = new Vector2?[row.Length];
        await Server.WaitAssertion(() =>
        {
            CreateCarpetPlanet();
            previous = session.AttachedEntity;
            Designate(11);
            Designate(11, 9);
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            var mission = Missions().Single();
            synchronized = SEntMan.GetNetEntity(mission);
            run = SComp<BlackstarRunComponent>(mission);
            var flight = SComp<BlackstarAirstrikeComponent>(mission);
            Assert.That(flight.Warning, Is.EqualTo(TimeSpan.FromSeconds(8)));
            Assert.That(flight.Whistle, Is.Null);
            Assert.That(flight.Heading, Is.EqualTo(Vector2.UnitY));
            Assert.That(BlackstarTargetingSystem.FootprintLength(run), Is.EqualTo(34.5f));
            Assert.That(run.Width, Is.EqualTo(11));
            Assert.That(run.BombOffsets, Has.Length.EqualTo(row.Length));
            Assert.That(BlackstarTargetingSystem.RunDelay(flight, run, 1), Is.EqualTo(TimeSpan.FromSeconds(0.25)));
            Assert.That(flight.FallTime, Is.EqualTo(TimeSpan.FromSeconds(0.6)));
            Assert.That(flight.VisibleFallTime, Is.EqualTo(TimeSpan.Zero));
            CheckBombMotion(flight, run);
            for (var i = 0; i < row.Length; i++)
            {
                var offset = new Vector2(i % 2 == 0 ? -2 : 2, (i - 5.5f) * 2.5f);
                expectedOffsets[i] = offset;
                Assert.That(run.BombOffsets![i], Is.EqualTo(offset));
                var span = BlackstarTargetingSystem.BombFallTime(flight, run, i);
                var release = flight.ImpactTime + BlackstarTargetingSystem.RunDelay(flight, run, i) - span;
                Assert.That(release, Is.EqualTo(flight.ImpactTime - flight.FallTime + TimeSpan.FromSeconds(i / 2 * 0.5)));
                Assert.That(span, Is.GreaterThan(BlackstarTargetingSystem.RunDelay(flight, run, 2)));
                var time = (float) (release - BlackstarTargetingSystem.RunOverhead(flight, run)).TotalSeconds;
                var plane = flight.Heading * time * flight.Speed;
                var start = BlackstarTargetingSystem.RunBombPath(flight, run, i, offset, 0);
                Assert.That(start.Offset.Y, Is.EqualTo(plane.Y).Within(0.001f));
                Assert.That(start.Offset.X, Is.EqualTo(offset.X));
                row[i] = SEntMan.SpawnAtPosition("MobHuman", Tile(11).Offset(offset));
            }
        });
        await RunSeconds(7.25f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(run.Next, Is.Zero);
            Assert.That(row.Select(Damage), Is.All.Zero);
        });
        await RunSeconds(0.4f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(run.Completed, Is.EqualTo(1));
            Assert.That(Damage(row[0]), Is.GreaterThan(0));
            Assert.That(row.Skip(1).Select(Damage), Is.All.Zero);
            // Join between impacts to exercise replication of an in-progress run.
            Assert.That(players.SetAttachedEntity(session, _user), Is.True);
        });
        await RunSeconds(1.22f);
        await Client.WaitAssertion(() =>
        {
            var uid = CEntMan.GetEntity(synchronized);
            var incoming = CComp<BlackstarRunComponent>(uid);
            Assert.That(incoming.BombOffsets, Is.EqualTo(expectedOffsets));
            var flight = CComp<BlackstarAirstrikeComponent>(uid);
            var elapsed = CGameTiming.CurTime - flight.ImpactTime;
            Assert.That(elapsed, Is.GreaterThan(TimeSpan.Zero));
            Assert.That(elapsed, Is.LessThan(BlackstarTargetingSystem.RunDelay(flight, incoming, incoming.Count - 1)));
        });
        await Server.WaitAssertion(() =>
        {
            Assert.That(run.Completed, Is.EqualTo(6));
            Assert.That(row.Take(6).Select(Damage), Is.All.GreaterThan(0));
            Assert.That(row.Skip(6).Select(Damage), Is.All.Zero);
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(run.Completed, Is.EqualTo(row.Length));
            Assert.That(row.Select(Damage), Is.All.GreaterThan(0));
            Assert.That(Damage(_user), Is.Zero);
        });
        await RunSeconds(3.5f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Missions(), Is.Empty);
            players.SetAttachedEntity(session, previous);
            Server.System<SharedMapSystem>().DeleteMap(_map);
        });
    }

    private static void CheckBombMotion(BlackstarAirstrikeComponent profile, BlackstarRunComponent run)
    {
        var flight = new BlackstarAirstrikeComponent
        {
            FallTime = profile.FallTime,
            ReleaseDistance = profile.ReleaseDistance,
            Speed = profile.Speed,
        };
        foreach (var direction in DirectionExtensions.AllDirections)
        {
            var heading = flight.Heading = direction.ToVec();
            for (var i = 0; i < 2; i++)
            {
                var impact = BlackstarTargetingSystem.BombOffset(run, heading, i);
                var previous = BlackstarTargetingSystem.RunBombPath(flight, run, i, impact, 0);
                var speed = 0f;
                for (var step = 1; step <= 20; step++)
                {
                    var path = BlackstarTargetingSystem.RunBombPath(flight, run, i, impact, step / 20f);
                    var delta = path.Offset - previous.Offset;
                    Assert.That(Vector2.Distance(Vector2.Normalize(delta), heading), Is.LessThan(0.001f));
                    Assert.That(delta.Length(), Is.GreaterThan(speed));
                    Assert.That(Vector2.Distance(path.Offset, path.Shadow),
                        Is.LessThan(Vector2.Distance(previous.Offset, previous.Shadow)));
                    speed = delta.Length();
                    previous = path;
                }

                Assert.That(previous.Offset, Is.EqualTo(impact));
                Assert.That(previous.Shadow, Is.EqualTo(impact));
                var span = BlackstarTargetingSystem.BombFallTime(flight, run, i);
                var elapsed = BlackstarTargetingSystem.RunDelay(flight, run, 2);
                var atRelease = BlackstarTargetingSystem.RunBombPath(flight, run, i, impact, (float) (elapsed / span));
                var next = BlackstarTargetingSystem.BombOffset(run, heading, i + 2);
                var rack = BlackstarTargetingSystem.RunBombPath(flight, run, i + 2, next, 0);
                Assert.That(Vector2.Dot(atRelease.Offset - rack.Offset, heading), Is.GreaterThan(profile.BombScale));
            }
        }
    }

    [Test]
    public async Task CarpetChecksTheWholeDiagonalAgainBeforeSpendingACharge()
    {
        var maps = Server.System<SharedMapSystem>();
        var gap = new Vector2i(16, 12);
        await Server.WaitAssertion(() =>
        {
            CreateCarpetPlanet();
            Designate(8);
            Designate(9, 1);
            Assert.That(Radio.Transmission, Is.Not.Null);
            maps.SetTile(_planet, SComp<MapGridComponent>(_planet), gap, Robust.Shared.Map.Tile.Empty);
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Radio.Transmission, Is.Null);
            Assert.That(Charges, Is.EqualTo(3));
            Assert.That(Missions(), Is.Empty);
            Designate(8);
            Designate(13, 5);
            Assert.That(Radio.Transmission, Is.Null);
            var grid = SComp<MapGridComponent>(_planet);
            maps.SetTile(_planet, grid, gap, maps.GetTileRef(_planet, grid, new Vector2i(8, 0)).Tile);
            Designate(8);
            Designate(3, -5);
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            var uid = Missions().Single();
            var heading = SComp<BlackstarAirstrikeComponent>(uid).Heading;
            var run = SComp<BlackstarRunComponent>(uid);
            Assert.That(heading, Is.EqualTo(-Vector2.Normalize(Vector2.One)));
            Assert.That(run.BombOffsets![0]!.Value.X, Is.GreaterThan(0));
            Assert.That(run.BombOffsets[^1]!.Value.X, Is.LessThan(0));
            Assert.That(Charges, Is.EqualTo(2));
            maps.DeleteMap(_map);
        });
    }

    [Test]
    public async Task CarpetLocksExteriorFacesAndSkipsNewRoofs()
    {
        BlackstarRunComponent run = default!;
        EntityUid wall = default;
        EntityUid covered = default;
        var roofs = Server.System<SharedRoofSystem>();
        await Server.WaitAssertion(() =>
        {
            CreateCarpetPlanet();
            wall = SEntMan.SpawnAtPosition("WallPlastitanium", Tile(9, -14));
            for (var y = -12; y <= -11; y++)
                roofs.SetRoof(_planet, new Vector2i(13, y), true);
            Designate(11);
            Designate(11, 1);
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            run = SComp<BlackstarRunComponent>(Missions().Single());
            var offsets = run.BombOffsets!;
            Assert.That(offsets[0]!.Value.Y, Is.LessThan(-14.5f));
            Assert.That(offsets[1], Is.Null);
            var last = Tile(11).Offset(offsets[^1]!.Value);
            covered = SEntMan.SpawnAtPosition("MobHuman", last);
            roofs.SetRoof(_planet, last.Position.Floored(), true);
        });
        await RunSeconds(11);
        await Server.WaitAssertion(() =>
        {
            Assert.That(run.Next, Is.EqualTo(12));
            Assert.That(run.Completed, Is.EqualTo(10));
            Assert.That(Damage(wall), Is.GreaterThan(0));
            Assert.That(Damage(covered), Is.Zero);
            Server.System<SharedMapSystem>().DeleteMap(_map);
        });
    }
}
