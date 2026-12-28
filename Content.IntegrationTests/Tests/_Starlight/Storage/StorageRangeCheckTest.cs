using System.Numerics;
using Content.Server._Starlight.Storage;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared._Starlight.Computers.RemoteControl;
using Content.Shared.Inventory;
using Content.Shared.Strip.Components;
using Content.Shared.Storage;
using Content.Shared.Timing;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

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

    [Test]
    public async Task AllowsRemoteStorageActionInControlledEntityRange()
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

        EntityUid remote = default;
        await Server.WaitAssertion(() =>
        {
            var coordinates = Transform.GetMapCoordinates(backpack);
            remote = SEntMan.Spawn("MobHuman",
                new MapCoordinates(coordinates.Position + new Vector2(0.5f, 0f), coordinates.MapId));
            var console = SEntMan.Spawn("RemoteControlConsole", Transform.GetMapCoordinates(SPlayer));
            var consoleComponent = SEntMan.GetComponent<RemoteControlConsoleComponent>(console);
            consoleComponent.RemoteBrain = remote;
            consoleComponent.Controller = SPlayer;
            consoleComponent.Users.Add(SPlayer);
            SEntMan.AddComponent<RemoteControlControllerComponent>(SPlayer).Consoles.Add(console);

            Transform.SetWorldPosition(SPlayer, Transform.GetWorldPosition(backpack) + new Vector2(100f, 0f));
            var rangeCheck = new RemoteControlInteractionCheckEvent(SPlayer, backpack);
            SEntMan.EventBus.RaiseEvent(EventSource.Local, ref rangeCheck);
            Assert.That(rangeCheck.RemoteEntity, Is.EqualTo(remote));
            Assert.That(rangeCheck.Allowed, Is.True);
        });

        var pdaNet = SEntMan.GetNetEntity(serverPda);
        var storageNet = SEntMan.GetNetEntity(backpack);
        await Client.WaitPost(() =>
            CEntMan.RaisePredictiveEvent(new StorageInteractWithItemEvent(pdaNet, storageNet)));
        await Server.WaitRunTicks(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(sys.TryGetContainingContainer((serverPda, null), out var container), Is.True);
            Assert.That(container!.Owner, Is.EqualTo(remote),
                "The action should use the in-range controlled entity, not its distant controller.");
        });
    }

    [Test]
    public async Task AllowsStorageActionThroughStrippingView()
    {
        var sys = Server.System<SharedContainerSystem>();
        var wearerNet = await Spawn("MobHuman");
        var wearer = ToServer(wearerNet);

        await SpawnTarget("DroneBag");
        var storage = STarget!.Value;

        await Server.WaitAssertion(() =>
        {
            SEntMan.RemoveComponent<UseDelayComponent>(storage);
            SetRangeCheckInterval(storage, 3600f);
        });
        await RunTicks(5);

        var pda = await PlaceInHands("AssistantPDA");
        var serverPda = ToServer(pda);
        await Interact();

        await Server.WaitAssertion(() =>
        {
            Assert.That(sys.TryGetContainingContainer((serverPda, null), out var container), Is.True);
            Assert.That(container!.Owner, Is.EqualTo(storage));

            Assert.That(Server.System<InventorySystem>().TryEquip(wearer, storage, "back", force: true), Is.True);
            Assert.That(SUiSys.HasUi(wearer, StrippingUiKey.Key), Is.True);
            SUiSys.OpenUi(wearer, StrippingUiKey.Key, SPlayer);

            var storageComponent = SEntMan.GetComponent<StorageComponent>(storage);
            Server.System<PrivateStorageSystem>().ToggleStorage(
                (storage, storageComponent), wearer, SPlayer, fromStrippingView: true);
        });
        await AwaitDoAfters();

        await Server.WaitAssertion(() =>
        {
            Assert.That(SUiSys.IsUiOpen(wearer, StrippingUiKey.Key, SPlayer), Is.True);
            Assert.That(SUiSys.IsUiOpen(storage, StorageComponent.StorageUiKey.Key, SPlayer), Is.True);
        });

        var pdaNet = SEntMan.GetNetEntity(serverPda);
        var storageNet = SEntMan.GetNetEntity(storage);
        await Client.WaitPost(() =>
            CEntMan.RaisePredictiveEvent(new StorageInteractWithItemEvent(pdaNet, storageNet)));
        await Server.WaitRunTicks(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SUiSys.IsUiOpen(wearer, StrippingUiKey.Key, SPlayer), Is.True);
            Assert.That(SUiSys.IsUiOpen(storage, StorageComponent.StorageUiKey.Key, SPlayer), Is.True);
            Assert.That(sys.TryGetContainingContainer((serverPda, null), out var container), Is.True);
            Assert.That(container!.Owner, Is.EqualTo(SPlayer),
                "A storage action through the open stripping view should be allowed.");
        });
    }

    private void SetRangeCheckInterval(EntityUid storage, float seconds)
    {
        Assert.That(SUiSys.TryGetInterfaceData(storage, StorageComponent.StorageUiKey.Key, out var data), Is.True);
        data!.ServerRangeCheckIntervalSeconds = seconds;
        SUiSys.SetUi(storage, StorageComponent.StorageUiKey.Key, data);
    }
}
