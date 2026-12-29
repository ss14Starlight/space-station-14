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
            SetRangeCheckInterval(backpack, 3600f);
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
        });

        var pdaNet = SEntMan.GetNetEntity(serverPda);
        var storageNet = SEntMan.GetNetEntity(backpack);

        await Client.WaitPost(() =>
            CEntMan.RaisePredictiveEvent(new StorageInteractWithItemEvent(pdaNet, storageNet)));
        await Server.WaitRunTicks(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(sys.TryGetContainingContainer((serverPda, null), out var container), Is.True);
            Assert.That(container!.Owner, Is.EqualTo(SPlayer),
                "The in-range control action must reach the server and pick up the item.");
        });

        await Interact();
        await Server.WaitAssertion(() =>
        {
            Assert.That(sys.TryGetContainingContainer((serverPda, null), out var container), Is.True);
            Assert.That(container!.Owner, Is.EqualTo(backpack));
        });

        await Server.WaitAssertion(() =>
        {
            Transform.SetWorldPosition(SPlayer, Transform.GetWorldPosition(backpack) + new Vector2(100f, 0f));
            Assert.That(SUiSys.IsUiOpen(backpack, StorageComponent.StorageUiKey.Key, SPlayer), Is.True);
        });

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

    private void SetRangeCheckInterval(EntityUid storage, float seconds)
    {
        Assert.That(SUiSys.TryGetInterfaceData(storage, StorageComponent.StorageUiKey.Key, out var data), Is.True);
        data!.ServerRangeCheckIntervalSeconds = seconds;
        SUiSys.SetUi(storage, StorageComponent.StorageUiKey.Key, data);
    }
}
