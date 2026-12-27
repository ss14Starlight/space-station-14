using System.Numerics;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Storage;
using Content.Shared.Timing;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Starlight.Storage;

public sealed class StorageRangeCheckTest : InteractionTest
{
    [Test]
    public async Task RejectsStorageActionOutOfRange()
    {
        var sys = Server.System<SharedContainerSystem>();

        await SpawnTarget("ClothingBackpack");
        var backpack = STarget!.Value;

        await Server.WaitAssertion(() =>
        {
            SEntMan.RemoveComponent<UseDelayComponent>(backpack);
            Assert.That(SUiSys.TryGetInterfaceData(backpack, StorageComponent.StorageUiKey.Key, out var data), Is.True);
            data!.ServerRangeCheckIntervalSeconds = 10f;
            SUiSys.SetUi(backpack, StorageComponent.StorageUiKey.Key, data);
        });
        await RunTicks(5);

        await Activate();
        await Server.WaitAssertion(() =>
            Assert.That(SUiSys.IsUiOpen(backpack, StorageComponent.StorageUiKey.Key, SPlayer), Is.True));

        var pda = await PlaceInHands("AssistantPDA");
        var serverPda = ToServer(pda);
        await Interact();

        await Server.WaitAssertion(() =>
        {
            Assert.That(sys.TryGetContainingContainer((serverPda, null), out var container), Is.True);
            Assert.That(container!.Owner, Is.EqualTo(backpack));

            Transform.SetWorldPosition(SPlayer, Transform.GetWorldPosition(backpack) + new Vector2(100f, 0f));
            Assert.That(SUiSys.IsUiOpen(backpack, StorageComponent.StorageUiKey.Key, SPlayer), Is.True);
        });

        var pdaNet = SEntMan.GetNetEntity(serverPda);
        var storageNet = SEntMan.GetNetEntity(backpack);
        await Client.WaitPost(() =>
            CEntMan.RaisePredictiveEvent(new StorageInteractWithItemEvent(pdaNet, storageNet)));
        await Server.WaitRunTicks(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SUiSys.IsUiOpen(backpack, StorageComponent.StorageUiKey.Key, SPlayer), Is.True,
                "The UI must still be open after the action is processed.");
            Assert.That(sys.TryGetContainingContainer((serverPda, null), out var container), Is.True);
            Assert.That(container!.Owner, Is.EqualTo(backpack));
        });
    }
}
