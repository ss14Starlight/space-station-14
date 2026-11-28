using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.GameTicking;
using Content.Server.Nuke;
using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.Cutscenes;
using Content.Shared.GameTicking;
using Robust.Client.Console;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using ClientCutsceneSystem = Content.Client._Starlight.Cutscenes.CutsceneSystem;
using ServerCutsceneSystem = Content.Server._Starlight.Cutscenes.CutsceneSystem;

namespace Content.IntegrationTests.Tests._Starlight.Cutscenes;

[TestFixture]
public sealed class CutsceneTest : GameTest
{
    public override PoolSettings PoolSettings => new()
    {
        DummyTicker = false,
        Connected = true,
        Dirty = true,
    };

    [Test]
    public async Task AllCutsceneVideosLoad()
    {
        var cutscenes = Server.System<ServerCutsceneSystem>();
        var protos = Server.ResolveDependency<IPrototypeManager>();

        await Server.WaitAssertion(() =>
        {
            foreach (var cutscene in protos.EnumeratePrototypes<CutscenePrototype>())
            {
                Assert.That(cutscene.Segments, Is.Not.Empty, $"Cutscene {cutscene.ID} has no segments.");
                foreach (var segment in cutscene.Segments)
                {
                    Assert.That(cutscenes.TryGetVideoHeader(segment.Video, out var header),
                        $"Cutscene {cutscene.ID} references an unreadable video {segment.Video}.");
                    Assert.That(header!.Duration, Is.GreaterThan(TimeSpan.Zero));
                }
            }
        });
    }

    [Test]
    public async Task NukeRoundEndWaitsForCutscene()
    {
        var ticker = Server.System<GameTicker>();
        var cutscenes = Server.System<ServerCutsceneSystem>();
        var clientCutscenes = Client.System<ClientCutsceneSystem>();
        var players = Server.ResolveDependency<ISharedPlayerManager>();

        await OverrideCVar(Side.Server, StarlightCCVars.CutsceneNukeDelay, 0.5f);
        await OverrideCVar(Side.Server, StarlightCCVars.CutsceneEndHold, 0.5f);

        var session = players.Sessions.Single();
        var mob = await Spawn(null);
        await Server.WaitPost(() => players.SetAttachedEntity(session, mob));
        await RunTicksSync(5);

        Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));

        // OwningStation null counts as a miss, GameTicker ends the round because EndRound is set.
        await Server.WaitPost(() => SEntMan.EventBus.RaiseEvent(EventSource.Local, new NukeExplodedEvent { EndRound = true }));

        Assert.Multiple(() =>
        {
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound), "Round ended before the cutscene.");
            Assert.That(cutscenes.IsPlaying, "Cutscene was not queued by the nuke.");
        });

        await RunSeconds(1f);

        Assert.Multiple(() =>
        {
            Assert.That(SEntMan.HasComponent<CutsceneFrozenComponent>(mob), "Player was not frozen during the cutscene.");
            Assert.That(clientCutscenes.IsPlaying, "Client is not showing the cutscene.");
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
        });

        // NukeStationMissed is 5.6 seconds of video, plus the 0.5 second end hold.
        await RunSeconds(6f);

        Assert.Multiple(() =>
        {
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.PostRound), "Round did not end after the cutscene.");
            Assert.That(cutscenes.IsPlaying, Is.False);
            Assert.That(clientCutscenes.IsPlaying, Is.False, "Client did not close the cutscene.");
            Assert.That(SEntMan.HasComponent<CutsceneFrozenComponent>(mob), Is.False, "Player stayed frozen.");
        });
    }

    [Test]
    public async Task PlayerJoiningMidCutsceneSeesIt()
    {
        var cutscenes = Server.System<ServerCutsceneSystem>();
        var clientCutscenes = Client.System<ClientCutsceneSystem>();
        var host = Client.ResolveDependency<IClientConsoleHost>();
        var net = Client.ResolveDependency<IClientNetManager>();
        var players = Server.ResolveDependency<ISharedPlayerManager>();

        await Server.WaitPost(() => Assert.That(cutscenes.Play("NukeStationMissed")));
        await RunSeconds(1f);
        Assert.That(clientCutscenes.IsPlaying);

        var name = players.Sessions.Single().Name;
        await Client.WaitPost(() => host.ExecuteCommand("disconnect"));
        await RunTicksSync(5);
        Assert.That(clientCutscenes.IsPlaying, Is.False, "Disconnecting should close the cutscene.");

        await RunSeconds(1f);
        Client.SetConnectTarget(Server);
        await Client.WaitPost(() => net.ClientConnect(null!, 0, name));
        await RunSeconds(1f);

        // Entity systems are recreated on reconnect.
        clientCutscenes = Client.System<ClientCutsceneSystem>();
        Assert.Multiple(() =>
        {
            Assert.That(cutscenes.IsPlaying, "The cutscene ended too early for this test.");
            Assert.That(clientCutscenes.IsPlaying, "A player who joined mid-cutscene does not see it.");
        });

        await Server.WaitPost(() => cutscenes.Stop());
        await RunTicksSync(5);
        Assert.That(clientCutscenes.IsPlaying, Is.False);
    }
}
