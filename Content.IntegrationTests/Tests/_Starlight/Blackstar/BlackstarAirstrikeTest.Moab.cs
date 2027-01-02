#nullable enable
using System.Linq;
using System.Numerics;
using Content.Shared._Starlight.Blackstar;
using Content.Shared.Actions;
using Content.Shared.Tag;
using Robust.Server.Player;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Starlight.Blackstar;

public sealed partial class BlackstarAirstrikeTest
{
    private static readonly ProtoId<TagPrototype> InstantDoAfters = "InstantDoAfters";

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    public async Task MoabRadioSpendsOneChargeOnlyForTheConfirmedImpact(bool instant, bool changed)
    {
        const BlackstarConfirmationKey key = BlackstarConfirmationKey.Key;
        var players = Server.ResolveDependency<IPlayerManager>();
        var session = players.Sessions.Single();
        EntityUid? previous = null;
        NetEntity radio = default;
        NetEntity action = default;
        NetCoordinates cursor = default;
        await Server.WaitAssertion(() =>
        {
            CreatePlanet("BlackstarRadioMOAB", new Box2(-8, -9, 27, 10));
            previous = session.AttachedEntity;
            Assert.That(players.SetAttachedEntity(session, _user), Is.True);
            if (instant)
                Server.System<TagSystem>().AddTag(_user, InstantDoAfters);

            Assert.That(Radio.Range, Is.EqualTo(24));
            radio = SEntMan.GetNetEntity(_radio);
            action = SEntMan.GetNetEntity(Radio.ActionEntity!.Value);
            cursor = SEntMan.GetNetCoordinates(new EntityCoordinates(_planet, Tile(22).Position + new Vector2(0.31f, -0.23f)));
        });
        await RunUntilSynced();
        await Client.WaitAssertion(() => CEntMan.RaisePredictiveEvent(new RequestPerformActionEvent(action, cursor)));
        await RunSeconds(0.5f);
        await RunUntilSynced();
        await Server.WaitAssertion(() =>
        {
            Assert.That(Charges, Is.EqualTo(1));
            Assert.That(Radio.Transmission, Is.Null);
            Assert.That(Missions(), Is.Empty);
            // A new wall moves the exposed impact face to the previous tile.
            if (changed)
                SEntMan.SpawnAtPosition("WallWood", Tile(22));
        });
        await Client.WaitAssertion(() =>
        {
            var ui = Client.System<SharedUserInterfaceSystem>();
            var uid = CEntMan.GetEntity(radio);
            Assert.That(ui.TryGetUiState<BlackstarConfirmationState>(uid, key, out var request), Is.True);
            Assert.That(request!.Seconds, Is.EqualTo(12));
            Assert.That(request.Radius, Is.EqualTo(16));
            ui.ClientSendUiMessage(uid, key, new BlackstarConfirmMessage(request.Id));
            ui.ClientSendUiMessage(uid, key, new BlackstarConfirmMessage(request.Id));
        });
        await RunSeconds(instant ? 0.5f : 2f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.System<SharedUserInterfaceSystem>().IsUiOpen(_radio, key, _user), Is.False);
            Assert.That(Radio.Transmission, Is.Null);
            Assert.That(Radio.PendingTarget, Is.Null);
            Assert.That(Charges, Is.EqualTo(changed ? 1 : 0));
            if (changed)
                Assert.That(Missions(), Is.Empty);
            else
            {
                var mission = Missions().Single();
                Assert.That(SComp<MetaDataComponent>(mission).EntityPrototype?.ID, Is.EqualTo("BlackstarMOAB"));
                Assert.That(Server.System<SharedTransformSystem>().GetMapCoordinates(mission).Position, Is.EqualTo(Tile(22).Position));
            }

            players.SetAttachedEntity(session, previous);
            Server.System<SharedMapSystem>().DeleteMap(_map);
        });
    }
}
