#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared.Coordinates;
using Content.Shared.Power.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Starlight.Power;

[TestFixture]
public sealed class ApcBatteryRecoveryTest : GameTest
{
    [TestPrototypes] private const string Prototypes = @"
- type: entity
  id: StarlightRecoveryGeneratorDummy
  components:
  - type: NodeContainer
    nodes:
      output:
        !type:CableDeviceNode
        nodeGroupID: MVPower
  - type: PowerSupplier
    voltage: Medium
  - type: Transform
    anchored: true

- type: entity
  id: StarlightRecoveryApcDummy
  components:
  - type: Battery
    netsync: false
    maxCharge: 10000
    startingCharge: 10000
  - type: PowerNetworkBattery
    maxChargeRate: 1000
    maxSupply: 1000
    supplyRampTolerance: 1000
  - type: BatteryCharger
    voltage: Medium
  - type: BatteryDischarger
    voltage: Apc
  - type: Apc
    voltage: Apc
  - type: NodeContainer
    nodes:
      input:
        !type:CableDeviceNode
        nodeGroupID: MVPower
      output:
        !type:CableDeviceNode
        nodeGroupID: Apc
  - type: Transform
    anchored: true
  - type: UserInterface
    interfaces:
      enum.ApcUiKey.Key:
        type: ApcBoundUserInterface

- type: entity
  id: StarlightRecoveryApcReceiverDummy
  components:
  - type: ApcPowerReceiver
  - type: ExtensionCableReceiver
  - type: Transform
    anchored: true
";

    [Test]
    public async Task ApcRecoversForSufficientInputOrFullCharge()
    {
        var server = Pair.Server;
        var entityManager = server.ResolveDependency<IEntityManager>();
        var batterySystem = entityManager.System<BatterySystem>();
        var extensionCableSystem = entityManager.System<ExtensionCableSystem>();
        var mapSystem = entityManager.System<SharedMapSystem>();

        EntityUid apcEntity = default;
        PowerSupplierComponent generatorSupplier = null!;
        BatteryComponent apcBattery = null!;
        PowerNetworkBatteryComponent apcNetworkBattery = null!;
        ApcComponent apc = null!;
        ApcPowerReceiverComponent receiver = null!;

        await server.WaitAssertion(() =>
        {
            mapSystem.CreateMap(out var mapId);
            var grid = mapSystem.CreateGridEntity(mapId);

            const int Range = 5;
            for (var i = 0; i < Range; i++)
            {
                mapSystem.SetTile(grid, new Vector2i(0, i), new Tile(1));
            }

            entityManager.SpawnAtPosition("CableMV", grid.Owner.ToCoordinates(0, 0));
            entityManager.SpawnAtPosition("CableMV", grid.Owner.ToCoordinates(0, 1));
            var generatorEntity = entityManager.SpawnAtPosition(
                "StarlightRecoveryGeneratorDummy",
                grid.Owner.ToCoordinates(0, 0));
            apcEntity = entityManager.SpawnAtPosition(
                "StarlightRecoveryApcDummy",
                grid.Owner.ToCoordinates(0, 1));

            var extensionEntity = entityManager.SpawnAtPosition(
                "CableApcExtension",
                grid.Owner.ToCoordinates(0, 1));
            var receiverEntity = entityManager.SpawnAtPosition(
                "StarlightRecoveryApcReceiverDummy",
                grid.Owner.ToCoordinates(0, Range - 1));

            generatorSupplier = entityManager.GetComponent<PowerSupplierComponent>(generatorEntity);
            generatorSupplier.MaxSupply = 100;
            generatorSupplier.SupplyRampTolerance = 100;

            apcBattery = entityManager.GetComponent<BatteryComponent>(apcEntity);
            apcNetworkBattery = entityManager.GetComponent<PowerNetworkBatteryComponent>(apcEntity);
            apc = entityManager.GetComponent<ApcComponent>(apcEntity);
            receiver = entityManager.GetComponent<ApcPowerReceiverComponent>(receiverEntity);
            receiver.Load = 500;

            extensionCableSystem.SetProviderTransferRange(extensionEntity, Range);
            extensionCableSystem.SetReceiverReceptionRange(receiverEntity, Range);
        });

        server.RunTicks(2);
        await server.WaitAssertion(() => Assert.That(receiver.Powered, Is.True));

        await server.WaitAssertion(() =>
        {
            batterySystem.SetCharge((apcEntity, apcBattery), 1);
        });
        server.RunTicks(2);
        await server.WaitAssertion(() =>
        {
            Assert.That(apc.BatteryRecoveryActive, Is.True);
            Assert.That(apcNetworkBattery.CanDischarge, Is.False);
            Assert.That(receiver.Powered, Is.False);
            Assert.That(
                apcNetworkBattery.CurrentReceiving * apcNetworkBattery.Efficiency,
                Is.LessThan(receiver.Load));
            Assert.That(batterySystem.GetCharge((apcEntity, apcBattery)), Is.GreaterThan(0f));
        });

        await server.WaitAssertion(() =>
        {
            generatorSupplier.MaxSupply = 1000;
            generatorSupplier.SupplyRampTolerance = 1000;
        });
        server.RunTicks(3);
        await server.WaitAssertion(() =>
        {
            Assert.That(apc.BatteryRecoveryActive, Is.False);
            Assert.That(apcNetworkBattery.CanDischarge, Is.True);
            Assert.That(receiver.Powered, Is.True);
        });

        await server.WaitAssertion(() =>
        {
            generatorSupplier.MaxSupply = 100;
            generatorSupplier.SupplyRampTolerance = 100;
            batterySystem.SetMaxCharge((apcEntity, apcBattery), 100);
            batterySystem.SetCharge((apcEntity, apcBattery), 0);
            Assert.That(apc.BatteryRecoveryActive, Is.True);
        });

        var resumedAtFullCharge = false;
        for (var i = 0; i < 100 && !resumedAtFullCharge; i++)
        {
            server.RunTicks(1);
            await server.WaitAssertion(() =>
            {
                resumedAtFullCharge =
                    !apc.BatteryRecoveryActive &&
                    apcNetworkBattery.CanDischarge &&
                    batterySystem.GetCharge((apcEntity, apcBattery)) >= apcBattery.MaxCharge;
            });
        }

        Assert.That(resumedAtFullCharge, Is.True, "APC should resume when its battery becomes full.");
        await server.WaitAssertion(() =>
        {
            Assert.That(
                apcNetworkBattery.CurrentReceiving * apcNetworkBattery.Efficiency,
                Is.LessThan(receiver.Load));
        });

        server.RunTicks(1);
        await server.WaitAssertion(() => Assert.That(receiver.Powered, Is.True));
    }
}
