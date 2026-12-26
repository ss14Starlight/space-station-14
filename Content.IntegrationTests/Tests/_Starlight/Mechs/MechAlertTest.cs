#nullable enable

using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Alert;
using Content.Shared.Vehicle.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Starlight.Mechs;

public sealed class MechAlertTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    private static readonly ProtoId<AlertPrototype> _integrityAlert = "MechIntegrity";

    [Test]
    public async Task AlertsClearedAfterExit()
    {
        await SpawnTarget("MechRipleyFilled");
        var mech = STarget!.Value;
        await RunTicks(5);

        await Server.WaitAssertion(() => Assert.That(Server.System<VehicleSystem>().TryEnter(mech, SPlayer), Is.True));
        await RunTicks(60);

        await Client.WaitAssertion(() =>
            Assert.That(Client.System<AlertsSystem>().IsShowingAlert(CPlayer, _integrityAlert), Is.True));

        await Server.WaitAssertion(() => Assert.That(Server.System<VehicleSystem>().TryExit(mech), Is.True));
        await RunTicks(60);

        await Client.WaitAssertion(() =>
            Assert.That(Client.System<AlertsSystem>().IsShowingAlert(CPlayer, _integrityAlert), Is.False));
    }
}
