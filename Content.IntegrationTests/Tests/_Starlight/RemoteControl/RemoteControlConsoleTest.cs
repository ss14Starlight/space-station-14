#nullable enable annotations

using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.Access.Systems;
using Content.Server._Starlight.Computers.RemoteControl;
using Content.Server.DeviceLinking.Systems;
using Content.Server._Starlight.Silicons;
using Content.Server.Power.EntitySystems;
using Content.Server.Silicons.Borgs;
using Content.Server.Wires;
using Content.Shared._Afterlight.Silicons.Borgs;
using Content.Shared._Starlight.Computers.RemoteControl;
using Content.Shared._Starlight.Mechs.Components;
using Content.Shared._Starlight.Silicons;
using Content.Shared._Starlight.Silicons.Borgs;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.CombatMode;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeviceLinking;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Power.Components;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.Borgs;
using Content.Shared.StatusIcon.Components;
using Content.Shared.Throwing;
using Content.Shared.UserInterface;
using Content.Shared.Vehicle.Components;
using Content.Shared.Vehicle.Systems;
using Content.Shared.Verbs;
using Content.Shared.Vehicle.Systems;
using Content.Shared.Weapons.Melee;
using Content.Shared.Wires;
using Robust.Server.Player;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Starlight.RemoteControl;

[TestOf(typeof(RemoteControlConsoleSystem))]
public sealed class RemoteControlConsoleTest : GameTest
{
    [TestPrototypes]
    private const string Prototypes = @"
-   type: entity
    id: RemoteControlRangeTestUi
    components:
    -   type: UserInterface
        interfaces:
            enum.BorgSwitchableTypeUiKey.SelectBorgType:
                type: BorgSelectTypeUserInterface
                interactionRange: 2
                requireInputValidation: true
-   type: entity
    id: RemoteControlHighPowerTestConsole
    parent: RemoteControlConsole
    components:
    -   type: RemoteControlConsole
        remoteControlPower: 51
-   type: entity
    id: RemoteControlTestAccessReader
    components:
    -   type: AccessReader
        access: [ [ Command ] ]
-   type: entity
    id: RemoteControlTestAi
    parent: AiHeld
    components:
    -   type: StationAIShuntable
";

    [Test]
    public async Task RemoteControlPortConnectionCopiesChannelAndDisconnects()
    {
        EntityUid? map = null;
        EntityUid remote = default;
        EntityUid consoleUid = default;

        try
        {
            await Server.WaitAssertion(() =>
            {
                var mapSystem = Server.System<SharedMapSystem>();
                map = mapSystem.CreateMap(out var mapId);
                var coordinates = new MapCoordinates(0, 0, mapId);
                remote = SEntMan.SpawnEntity("PlushieRouny", coordinates);
                consoleUid = SEntMan.SpawnEntity("RemoteControlConsole", coordinates);
                var remoteBrain = SEntMan.GetComponent<RemoteControlBrainComponent>(remote);
                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                var deviceLink = Server.System<DeviceLinkSystem>();

                deviceLink.LinkDefaults(null, consoleUid, remote);

                Assert.Multiple(() =>
                {
                    Assert.That(console.Channel, Is.EqualTo(remoteBrain.Channel));
                    Assert.That(console.RemoteBrain, Is.EqualTo(remote));
                    Assert.That(deviceLink.GetLinks(consoleUid, remote), Is.Not.Empty);
                });
            });

            await RunSeconds(0.1f);
            await Server.WaitAssertion(() =>
            {
                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                var deviceLink = Server.System<DeviceLinkSystem>();

                Assert.Multiple(() =>
                {
                    Assert.That(console.Channel, Is.Not.Null);
                    Assert.That(console.RemoteBrain, Is.EqualTo(remote));
                    Assert.That(deviceLink.GetLinks(consoleUid, remote), Is.Empty);
                });
            });
        }
        finally
        {
            if (map is { } mapUid)
                await Server.WaitPost(() => SEntMan.DeleteEntity(mapUid));
        }
    }

    [Test]
    public async Task RemoteControlledBorgVehicleUsesControllerAccess()
    {
        EntityUid? map = null;

        try
        {
            await Server.WaitAssertion(() =>
            {
                var mapSystem = Server.System<SharedMapSystem>();
                map = mapSystem.CreateMap(out var mapId);
                var coordinates = new MapCoordinates(0, 0, mapId);
                var borg = SEntMan.Spawn("PlayerBorgChassis", coordinates);
                var accessSystem = Server.System<AccessSystem>();
                Assert.That(accessSystem.TrySetTags(borg, new[] { new ProtoId<AccessLevelPrototype>("Command") }), Is.True);
                accessSystem.SetAccessEnabled(borg, true);

                var controller = SEntMan.Spawn(null, coordinates);
                var consoleUid = SEntMan.Spawn("RemoteControlConsole", coordinates);
                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                console.RemoteBrain = borg;
                SetTestController(consoleUid, console, controller);

                var accessReaderUid = SEntMan.Spawn("RemoteControlTestAccessReader", coordinates);
                var accessReader = Server.System<AccessReaderSystem>();
                Assert.That(accessReader.IsAllowed(borg, accessReaderUid), Is.False);

                var bigBox = SEntMan.Spawn("BigBox", coordinates);
                var vehicleSystem = Server.System<VehicleSystem>();
                var vehicle = SEntMan.GetComponent<VehicleComponent>(bigBox);
                Assert.That(vehicleSystem.TrySetOperator((bigBox, vehicle), borg), Is.True);

                Assert.That(accessReader.IsAllowed(bigBox, accessReaderUid), Is.False,
                    "The BigBox must use the remote controller's access, not the borg's own access.");

                SEntMan.AddComponent<AccessComponent>(controller);
                Assert.That(accessSystem.TrySetTags(controller, new[] { new ProtoId<AccessLevelPrototype>("Command") }), Is.True);
                accessSystem.SetAccessEnabled(controller, true);
                Assert.That(accessReader.IsAllowed(bigBox, accessReaderUid), Is.True,
                    "The BigBox must allow access granted to the remote controller.");
            });
        }
        finally
        {
            if (map is { } mapUid)
                await Server.WaitPost(() => SEntMan.DeleteEntity(mapUid));
        }
    }

    [TestCase("PlushieRouny")]
    [TestCase("PlushieFlox")]
    public async Task RemoteControlCanConnectToMobileEntityByChannel(string plushiePrototype)
    {
        EntityUid? map = null;
        EntityUid remote = default;
        EntityUid secondRemote = default;
        EntityUid consoleUid = default;
        EntityUid controller = default;
        RemoteControlConsoleComponent console = default!;
        RemoteControlBrainComponent remoteBrain = default!;
        RemoteControlBrainComponent secondRemoteBrain = default!;
        RemoteControlBrainSystem brainSystem = default!;
        SharedUserInterfaceSystem userInterface = default!;
        var missingChannel = 0;

        void SetChannel(string? channel)
            => SEntMan.EventBus.RaiseLocalEvent(consoleUid,
                new RemoteControlSetChannelMessage
                {
                    Actor = controller,
                    UiKey = RemoteControlSettingsUIKey.Key,
                    Channel = channel
                });

        try
        {
            await Server.WaitAssertion(() =>
            {
                var mapSystem = Server.System<SharedMapSystem>();
                map = mapSystem.CreateMap(out var mapId);
                var coordinates = new MapCoordinates(0, 0, mapId);
                remote = SEntMan.SpawnEntity(plushiePrototype, coordinates);
                secondRemote = SEntMan.SpawnEntity("PlushieRouny", coordinates);
                var dynamicBrainEntity = SEntMan.SpawnEntity(null, coordinates);
                var dynamicBrain = SEntMan.AddComponent<RemoteControlBrainComponent>(dynamicBrainEntity);
                brainSystem = Server.System<RemoteControlBrainSystem>();
                var collisionChannel = RemoteControlChannel.ChannelCount - 1;
                while (brainSystem.TryGetBrain(collisionChannel, out _))
                    collisionChannel--;

                var firstCollisionBrainEntity = SEntMan.SpawnEntity(null, coordinates);
                var secondCollisionBrainEntity = SEntMan.SpawnEntity(null, coordinates);
                var firstCollisionBrain = new RemoteControlBrainComponent { Channel = collisionChannel };
                var secondCollisionBrain = new RemoteControlBrainComponent { Channel = collisionChannel };
                SEntMan.AddComponent(firstCollisionBrainEntity, firstCollisionBrain);
                SEntMan.AddComponent(secondCollisionBrainEntity, secondCollisionBrain);

                consoleUid = SEntMan.SpawnEntity("RemoteControlConsole", coordinates);
                controller = SEntMan.SpawnEntity("MobHuman", coordinates);
                console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                remoteBrain = SEntMan.GetComponent<RemoteControlBrainComponent>(remote);
                secondRemoteBrain = SEntMan.GetComponent<RemoteControlBrainComponent>(secondRemote);
                userInterface = Server.System<SharedUserInterfaceSystem>();
                console.Users.Add(controller);

                var formattedChannel = RemoteControlChannel.Format(remoteBrain.Channel);
                Assert.That(formattedChannel, Has.Length.EqualTo(RemoteControlChannel.DigitCount));
                Assert.That(RemoteControlChannel.TryParse(formattedChannel, out var parsedChannel), Is.True);
                Assert.That(parsedChannel, Is.EqualTo(remoteBrain.Channel));
                Assert.That(secondRemoteBrain.Channel, Is.Not.EqualTo(remoteBrain.Channel));
                Assert.That(RemoteControlChannel.IsValid(dynamicBrain.Channel), Is.True);
                Assert.That(dynamicBrain.Channel, Is.Not.EqualTo(remoteBrain.Channel));
                Assert.That(firstCollisionBrain.Channel, Is.EqualTo(collisionChannel));
                Assert.That(RemoteControlChannel.IsValid(secondCollisionBrain.Channel), Is.True);
                Assert.That(secondCollisionBrain.Channel, Is.Not.EqualTo(firstCollisionBrain.Channel));
                Assert.That(brainSystem.TryGetBrain(firstCollisionBrain.Channel, out var firstRegisteredBrain), Is.True);
                Assert.That(firstRegisteredBrain, Is.EqualTo(firstCollisionBrainEntity));
                Assert.That(brainSystem.TryGetBrain(secondCollisionBrain.Channel, out var secondRegisteredBrain), Is.True);
                Assert.That(secondRegisteredBrain, Is.EqualTo(secondCollisionBrainEntity));
                Assert.That(Server.System<RemoteControlBrainSystem>()
                    .TryGetBrain(dynamicBrain.Channel, out var registeredDynamicBrain), Is.True);
                Assert.That(registeredDynamicBrain, Is.EqualTo(dynamicBrainEntity));
                Assert.That(Server.System<RemoteControlBrainSystem>()
                    .TryGetBrain(remoteBrain.Channel, out var registeredBrain), Is.True);
                Assert.That(registeredBrain, Is.EqualTo(remote));

                Assert.That(userInterface.HasUi(consoleUid, RemoteControlSettingsUIKey.Key), Is.True);
                Assert.That(userInterface.TryOpenUi(consoleUid, RemoteControlUIKey.Key, controller), Is.True);
                SEntMan.EventBus.RaiseLocalEvent(consoleUid,
                    new RemoteControlOpenSettingsMessage
                    {
                        Actor = controller,
                        UiKey = RemoteControlUIKey.Key
                    });
                Assert.That(userInterface.IsUiOpen(consoleUid, RemoteControlSettingsUIKey.Key, controller), Is.True);
                Assert.That(userInterface.TryGetUiState<RemoteControlSettingsBuiState>(
                    consoleUid, RemoteControlSettingsUIKey.Key, out var initialSettingsState), Is.True);
                Assert.That(initialSettingsState!.Channel, Is.Empty);
                Assert.That(initialSettingsState.Connected, Is.False);

                missingChannel = RemoteControlChannel.ChannelCount - 1;
                while (brainSystem.TryGetBrain(missingChannel, out _))
                    missingChannel--;

                SetChannel("1000000");
                Assert.That(console.Channel, Is.Null, "Out-of-range channels should be rejected.");
                Assert.That(userInterface.TryGetUiState<RemoteControlSettingsBuiState>(
                    consoleUid, RemoteControlSettingsUIKey.Key, out var invalidSettingsState), Is.True);
                Assert.That(invalidSettingsState!.Error, Is.EqualTo(Loc.GetString("remote-control-settings-invalid-channel")));

                SetChannel(RemoteControlChannel.Format(missingChannel));
                Assert.That(console.Channel, Is.Null, "A second channel request within one second should be rejected.");
                Assert.That(userInterface.TryGetUiState<RemoteControlSettingsBuiState>(
                    consoleUid, RemoteControlSettingsUIKey.Key, out var rateLimitedSettingsState), Is.True);
                Assert.That(rateLimitedSettingsState!.Error, Is.Empty);
            });

            await RunSeconds(1.1f);
            await Server.WaitAssertion(() =>
            {
                SetChannel(RemoteControlChannel.Format(missingChannel));
                Assert.That(console.Channel, Is.EqualTo(missingChannel));
                Assert.That(console.RemoteBrain, Is.Null);
                Assert.That(userInterface.TryGetUiState<RemoteControlSettingsBuiState>(
                    consoleUid, RemoteControlSettingsUIKey.Key, out var disconnectedSettingsState), Is.True);
                Assert.That(disconnectedSettingsState!.Channel, Is.EqualTo(RemoteControlChannel.Format(missingChannel)));
                Assert.That(disconnectedSettingsState.Connected, Is.False);
                Assert.That(disconnectedSettingsState.Error, Is.Null);

                SetChannel(RemoteControlChannel.Format(remoteBrain.Channel));
                Assert.That(console.Channel, Is.EqualTo(missingChannel));
                Assert.That(console.RemoteBrain, Is.Null);
                Assert.That(userInterface.TryGetUiState<RemoteControlSettingsBuiState>(
                    consoleUid, RemoteControlSettingsUIKey.Key, out var rejectedSettingsState), Is.True);
                Assert.That(rejectedSettingsState!.Error, Is.Empty);
            });

            await RunSeconds(1.1f);
            await Server.WaitAssertion(() =>
            {
                SetChannel(RemoteControlChannel.Format(remoteBrain.Channel));
                Assert.That(console.Channel, Is.EqualTo(remoteBrain.Channel));
                Assert.That(console.RemoteBrain, Is.EqualTo(remote));
                Assert.That(userInterface.TryGetUiState<RemoteControlSettingsBuiState>(
                    consoleUid, RemoteControlSettingsUIKey.Key, out var connectedSettingsState), Is.True);
                Assert.That(connectedSettingsState!.Channel, Is.EqualTo(RemoteControlChannel.Format(remoteBrain.Channel)));
                Assert.That(connectedSettingsState.Connected, Is.True);
                Assert.That(connectedSettingsState.Error, Is.Null);

                var toggleMessage = new RemoteControlToggleMessage
                {
                    Actor = controller,
                    UiKey = RemoteControlUIKey.Key
                };
                SEntMan.EventBus.RaiseLocalEvent(consoleUid, toggleMessage);

                var remoteControl = Server.System<SharedRemoteControlConsoleSystem>();
                Assert.Multiple(() =>
                {
                    Assert.That(SEntMan.HasComponent<RemoteControlBrainComponent>(remote), Is.True);
                    Assert.That(console.RemoteBrain, Is.EqualTo(remote));
                    Assert.That(remoteControl.TryGetBody((consoleUid, console), out var body), Is.True);
                    Assert.That(body, Is.EqualTo(remote));
                    Assert.That(console.Controller, Is.EqualTo(controller));
                    Assert.That(SEntMan.HasComponent<RemoteControlActiveComponent>(remote), Is.True);
                    Assert.That(SEntMan.HasComponent<StatusIconComponent>(remote), Is.True);
                    Assert.That(SEntMan.GetComponent<RelayInputMoverComponent>(controller).RelayEntity,
                        Is.EqualTo(remote));
                });

                SEntMan.EventBus.RaiseLocalEvent(consoleUid, toggleMessage);
                Assert.That(SEntMan.HasComponent<RemoteControlActiveComponent>(remote), Is.False);
                Assert.That(SEntMan.HasComponent<RelayInputMoverComponent>(controller), Is.False);

                SetChannel(RemoteControlChannel.Format(secondRemoteBrain.Channel));
                Assert.That(console.Channel, Is.EqualTo(remoteBrain.Channel));
                Assert.That(console.RemoteBrain, Is.EqualTo(remote));
                Assert.That(userInterface.TryGetUiState<RemoteControlSettingsBuiState>(
                    consoleUid, RemoteControlSettingsUIKey.Key, out var rejectedSettingsState), Is.True);
                Assert.That(rejectedSettingsState!.Error, Is.Empty);
            });

            await RunSeconds(1.1f);
            await Server.WaitAssertion(() =>
            {
                SetChannel(RemoteControlChannel.Format(secondRemoteBrain.Channel));
                Assert.That(console.Channel, Is.EqualTo(secondRemoteBrain.Channel));
                Assert.That(console.RemoteBrain, Is.EqualTo(secondRemote));
            });

            await RunSeconds(1.1f);
            await Server.WaitAssertion(() =>
            {
                SetChannel(null);
                Assert.That(console.RemoteBrain, Is.Null);
                Assert.That(console.Channel, Is.Null);
            });
        }
        finally
        {
            if (map is { } mapUid)
                await Server.WaitPost(() => SEntMan.DeleteEntity(mapUid));
        }
    }

    [Test]
    public async Task RemoteControlRequiresKinematicController()
    {
        EntityUid? map = null;

        try
        {
            await Server.WaitAssertion(() =>
            {
                var mapSystem = Server.System<SharedMapSystem>();
                var userInterface = Server.System<SharedUserInterfaceSystem>();
                map = mapSystem.CreateMap(out var mapId);
                var coordinates = new MapCoordinates(0, 0, mapId);
                var remote = SEntMan.SpawnEntity("RemoteControlRangeTestUi", coordinates);
                var consoleUid = SEntMan.SpawnEntity("RemoteControlConsole", coordinates);
                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                var controller = SEntMan.SpawnEntity("MobHuman", coordinates);
                console.RemoteBrain = remote;

                Assert.That(userInterface.TryOpenUi(consoleUid, RemoteControlUIKey.Key, controller), Is.True);
                SEntMan.EventBus.RaiseLocalEvent(consoleUid,
                    new RemoteControlToggleMessage
                    {
                        Actor = controller,
                        UiKey = RemoteControlUIKey.Key
                    });

                Assert.That(console.Controller, Is.Null);
                Assert.That(SEntMan.HasComponent<RelayInputMoverComponent>(controller), Is.False);
                Assert.That(userInterface.TryGetUiState<RemoteControlConsoleBuiState>(
                    consoleUid, RemoteControlUIKey.Key, out var state), Is.True);
                Assert.That(state!.Controller, Is.Null);
            });
        }
        finally
        {
            if (map is { } mapUid)
                await Server.WaitPost(() => SEntMan.DeleteEntity(mapUid));
        }
    }

    [Test]
    public async Task ToyRemoteUseActivatesAndControlsSelectedBrain() => await Server.WaitAssertion(() =>
    {
        var mapSystem = Server.System<SharedMapSystem>();
        var ui = Server.System<SharedUserInterfaceSystem>();
        var hands = Server.System<SharedHandsSystem>();
        var interaction = Server.System<SharedInteractionSystem>();
        var map = mapSystem.CreateMap(out var mapId);

        try
        {
            var coordinates = new MapCoordinates(0, 0, mapId);
            var toyRemote = SEntMan.Spawn("HandheldRemoteControlToy", coordinates);
            var remote = SEntMan.SpawnEntity("PlushieRouny", coordinates);
            var user = SEntMan.SpawnEntity("MobHuman", coordinates);
            var activatable = SEntMan.GetComponent<ActivatableUIComponent>(toyRemote);
            var itemToggle = SEntMan.GetComponent<ItemToggleComponent>(toyRemote);
            var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(toyRemote);
            var remoteBrain = SEntMan.GetComponent<RemoteControlBrainComponent>(remote);

            Assert.That(activatable.Key, Is.EqualTo(RemoteControlSettingsUIKey.Key));
            Assert.That(hands.TryPickupAnyHand(user, toyRemote), Is.True);
            Assert.That(ui.TryOpenUi(toyRemote, RemoteControlSettingsUIKey.Key, user), Is.True);
            SEntMan.EventBus.RaiseLocalEvent(toyRemote,
                new RemoteControlSetChannelMessage
                {
                    Actor = user,
                    UiKey = RemoteControlSettingsUIKey.Key,
                    Channel = RemoteControlChannel.Format(remoteBrain.Channel)
                });
            Assert.That(console.RemoteBrain, Is.EqualTo(remote));
            Assert.That(console.Controller, Is.Null,
                "Selecting a brain while the toy is inactive should not start control.");
            Assert.That(SEntMan.HasComponent<RelayInputMoverComponent>(user), Is.False);
            ui.CloseUi(toyRemote, RemoteControlSettingsUIKey.Key, user);

            Assert.That(itemToggle.Activated, Is.False);
            interaction.UseInHandInteraction(user, toyRemote);

            Assert.That(itemToggle.Activated, Is.True, "Using the toy remote should activate its toggle.");
            Assert.That(ui.IsUiOpen(toyRemote, RemoteControlSettingsUIKey.Key, user), Is.True);
            Assert.That(console.Controller, Is.EqualTo(user));
            Assert.That(Server.System<SharedRemoteControlConsoleSystem>()
                .TryGetControlledEntity(user, out var controlledEntity), Is.True);
            Assert.That(controlledEntity, Is.EqualTo(remote));
            Assert.That(SEntMan.GetComponent<RelayInputMoverComponent>(user).RelayEntity, Is.EqualTo(remote));
        }
        finally
        {
            SEntMan.DeleteEntity(map);
        }
    });

    [Test]
    public async Task ToyRemoteControlsBrainSelectedAfterActivation() =>
        await Server.WaitAssertion(() =>
        {
            var mapSystem = Server.System<SharedMapSystem>();
            var ui = Server.System<SharedUserInterfaceSystem>();
            var hands = Server.System<SharedHandsSystem>();
            var interaction = Server.System<SharedInteractionSystem>();
            var map = mapSystem.CreateMap(out var mapId);

            try
            {
                var coordinates = new MapCoordinates(0, 0, mapId);
                var toyRemote = SEntMan.Spawn("HandheldRemoteControlToy", coordinates);
                var remote = SEntMan.SpawnEntity("PlushieRouny", coordinates);
                var user = SEntMan.SpawnEntity("MobHuman", coordinates);
                var itemToggle = SEntMan.GetComponent<ItemToggleComponent>(toyRemote);
                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(toyRemote);
                var remoteBrain = SEntMan.GetComponent<RemoteControlBrainComponent>(remote);

                Assert.That(hands.TryPickupAnyHand(user, toyRemote), Is.True);
                interaction.UseInHandInteraction(user, toyRemote);

                Assert.That(itemToggle.Activated, Is.True, "Using the toy remote should activate its toggle.");
                Assert.That(console.Controller, Is.Null);
                Assert.That(SEntMan.HasComponent<RelayInputMoverComponent>(user), Is.False);
                Assert.That(ui.IsUiOpen(toyRemote, RemoteControlSettingsUIKey.Key, user), Is.True);

                SEntMan.EventBus.RaiseLocalEvent(toyRemote,
                    new RemoteControlSetChannelMessage
                    {
                        Actor = user,
                        UiKey = RemoteControlSettingsUIKey.Key,
                        Channel = RemoteControlChannel.Format(remoteBrain.Channel)
                    });

                Assert.That(console.RemoteBrain, Is.EqualTo(remote));
                Assert.That(console.Controller, Is.EqualTo(user));
                var remoteControl = Server.System<SharedRemoteControlConsoleSystem>();
                Assert.That(remoteControl.TryGetControlledEntity(user, out var controlledEntity), Is.True);
                Assert.That(controlledEntity, Is.EqualTo(remote));
                Assert.That(SEntMan.GetComponent<RelayInputMoverComponent>(user).RelayEntity, Is.EqualTo(remote));
            }
            finally
            {
                SEntMan.DeleteEntity(map);
            }
        });

    [Test]
    public async Task RemoteControlBrainChannelIsOnlyExaminableOnTheBrainAtCloseRange() =>
        await Server.WaitAssertion(() =>
        {
            var mapSystem = Server.System<SharedMapSystem>();
            var map = mapSystem.CreateMap(out var mapId);

            try
            {
                var coordinates = new MapCoordinates(0, 0, mapId);
                var user = SEntMan.SpawnEntity("MobHuman", coordinates);
                var chassis = SEntMan.SpawnEntity("BorgChassisGeneric", coordinates);
                var brain = SEntMan.SpawnEntity("RemoteControlBrain", coordinates);
                var chassisComponent = SEntMan.GetComponent<BorgChassisComponent>(chassis);
                Assert.That(Server.System<SharedContainerSystem>().Insert(brain, chassisComponent.BrainContainer), Is.True);

                var channelVerbText = Loc.GetString("remote-control-brain-channel-verb");
                var nearbyBrainVerbs = GetExamineVerbs(SEntMan, brain, user, canInteract: true, canAccess: true);
                Assert.That(nearbyBrainVerbs.Verbs.Any(verb => verb.Text == channelVerbText), Is.True);

                var distantBrainVerbs = GetExamineVerbs(SEntMan, brain, user, canInteract: false, canAccess: true);
                Assert.That(distantBrainVerbs.Verbs.Any(verb => verb.Text == channelVerbText), Is.False);

                var chassisVerbs = GetExamineVerbs(SEntMan, chassis, user, canInteract: true, canAccess: true);
                Assert.That(chassisVerbs.Verbs.Any(verb => verb.Text == channelVerbText), Is.False);
            }
            finally
            {
                SEntMan.DeleteEntity(map);
            }
        });

    private static GetVerbsEvent<ExamineVerb> GetExamineVerbs(
        IEntityManager entityManager,
        EntityUid target,
        EntityUid user,
        bool canInteract,
        bool canAccess)
    {
        var args = new GetVerbsEvent<ExamineVerb>(user, target, null, null, canInteract, canInteract, canAccess, []);
        entityManager.EventBus.RaiseLocalEvent(target, args);
        return args;
    }

    [TestCase(false, 1, true)]
    [TestCase(false, 10, false)]
    [TestCase(true, 1, true)]
    [TestCase(true, 10, false)]
    public async Task UiMessagesRespectRemoteRange(bool controlling, int distance, bool expectedOpen)
    {
        await Server.WaitAssertion(() =>
        {
            var mapSystem = Server.System<SharedMapSystem>();
            var ui = Server.System<SharedUserInterfaceSystem>();
            var map = mapSystem.CreateMap(out var mapId);

            try
            {
                var target = SEntMan.SpawnEntity("RemoteControlRangeTestUi", new MapCoordinates(0, 0, mapId));
                var user = SEntMan.SpawnEntity(null, new MapCoordinates(controlling ? 100 : distance, 0, mapId));
                if (controlling)
                {
                    var remote = SEntMan.SpawnEntity(null, new MapCoordinates(distance, 0, mapId));
                    var consoleUid = SEntMan.SpawnEntity(null, new MapCoordinates(100, 0, mapId));
                    var console = SEntMan.AddComponent<RemoteControlConsoleComponent>(consoleUid);
                    console.RemoteBrain = remote;
                    SetTestController(consoleUid, console, user);
                    console.Users.Add(user);
                }

                var key = BorgSwitchableTypeUiKey.SelectBorgType;
                Assert.DoesNotThrow(() => ui.OpenUi(target, key, user));
                Assert.That(ui.IsUiOpen(target, key, user), Is.EqualTo(expectedOpen));
            }
            finally
            {
                SEntMan.DeleteEntity(map);
            }
        });

        if (controlling && expectedOpen)
            await AssertCrossMapMirroredUiOpensAndRespectsRange();
    }

    private async Task AssertCrossMapMirroredUiOpensAndRespectsRange()
    {
        EntityUid? map = null;
        EntityUid? controllerMap = null;
        EntityUid target = default;
        EntityUid user = default;
        EntityUid remote = default;
        NetEntity targetNet = default;
        NetEntity userNet = default;
        ICommonSession session = null;
        EntityUid? previousAttachedEntity = null;
        var targetInsertedIntoRemoteContainer = false;
        var defaultAccessAllowsController = true;
        var remoteAccessAllowsTarget = false;
        var key = BorgSwitchableTypeUiKey.SelectBorgType;

        try
        {
            await Server.WaitAssertion(() =>
            {
                var mapSystem = Server.System<SharedMapSystem>();
                map = mapSystem.CreateMap(out var mapId);
                controllerMap = mapSystem.CreateMap(out var controllerMapId);
                target = SEntMan.SpawnEntity("RemoteControlRangeTestUi", new MapCoordinates(0, 0, mapId));
                remote = SEntMan.SpawnEntity(null, new MapCoordinates(1, 0, mapId));
                user = SEntMan.SpawnEntity(null, new MapCoordinates(100, 0, controllerMapId));
                targetNet = SEntMan.GetNetEntity(target);
                userNet = SEntMan.GetNetEntity(user);
                var consoleUid = SEntMan.SpawnEntity(null, new MapCoordinates(100, 0, controllerMapId));
                var console = SEntMan.AddComponent<RemoteControlConsoleComponent>(consoleUid);
                console.RemoteBrain = remote;
                SetTestController(consoleUid, console, user);
                console.Users.Add(user);

                var playerManager = Server.ResolveDependency<IPlayerManager>();
                session = playerManager.Sessions.Single();
                previousAttachedEntity = session.AttachedEntity;
                Assert.That(playerManager.SetAttachedEntity(session, user), Is.True);
                SEntMan.AddComponent<BorgSwitchableTypeComponent>(target);

                var ui = Server.System<SharedUserInterfaceSystem>();
                var uiOpenAttemptTestSystem = Server.System<RemoteControlUiOpenAttemptTestSystem>();
                uiOpenAttemptTestSystem.Watch(target, user);
                var containers = Server.System<SharedContainerSystem>();
                var remoteContainer = containers.EnsureContainer<Container>(remote, "test-hand");
                targetInsertedIntoRemoteContainer = containers.Insert(target, remoteContainer);
                var interaction = Server.System<SharedInteractionSystem>();
                defaultAccessAllowsController = interaction.CanAccess(user, target);
                remoteAccessAllowsTarget = interaction.CanAccess(remote, target);
                Assert.That(SEntMan.GetComponent<TransformComponent>(target).MapID,
                    Is.Not.EqualTo(SEntMan.GetComponent<TransformComponent>(user).MapID),
                    "The UI target and controller must be on different maps.");
                Assert.That(ui.TryGetInterfaceData((target, null), key, out var interfaceData), Is.True);
                Assert.That(interfaceData?.RequireInputValidation, Is.True,
                    "The test must exercise validated bound-interface opens.");
                Assert.That(ui.IsUiOpen(target, key, user), Is.False,
                    "The mirrored controller UI must start closed.");
                Assert.DoesNotThrow(() => ui.OpenUi(target, key, remote));
                Assert.That(ui.IsUiOpen(target, key, remote), Is.True);
                Assert.That(ui.IsUiOpen(target, key, user), Is.False,
                    "The controller UI should remain closed until the deferred mirror open.");
                Assert.That(ui.GetUiRange(target, key), Is.Zero);
            });
            Assert.That(targetInsertedIntoRemoteContainer, Is.True,
                "The UI target must be contained by the remote body to exercise container access validation.");
            Assert.That(defaultAccessAllowsController, Is.False,
                "A controller outside the remote body's container must fail the default access check.");
            Assert.That(remoteAccessAllowsTarget, Is.True,
                "The remote body must be able to access the UI target in its container.");

            await Server.WaitRunTicks(1);
            var controllerUiOpen = false;
            var controllerOpenAttempted = false;
            var controllerUiWasOpenAtAttempt = true;
            var interactionRangeAtAttempt = float.NaN;
            var controllerAccessibilityChecked = false;
            var controllerAccessibilityHandled = false;
            var controllerAccessible = false;
            await Server.WaitAssertion(() =>
            {
                var ui = Server.System<SharedUserInterfaceSystem>();
                var uiOpenAttemptTestSystem = Server.System<RemoteControlUiOpenAttemptTestSystem>();
                controllerUiOpen = ui.IsUiOpen(target, key, user);
                controllerOpenAttempted = uiOpenAttemptTestSystem.ControllerOpenAttempted;
                controllerUiWasOpenAtAttempt = uiOpenAttemptTestSystem.ControllerUiWasOpenAtAttempt;
                interactionRangeAtAttempt = uiOpenAttemptTestSystem.InteractionRangeAtAttempt;
                controllerAccessibilityChecked = uiOpenAttemptTestSystem.ControllerAccessibilityChecked;
                controllerAccessibilityHandled = uiOpenAttemptTestSystem.ControllerAccessibilityHandled;
                controllerAccessible = uiOpenAttemptTestSystem.ControllerAccessible;
            });
            Assert.That(controllerUiOpen, Is.True,
                "The first cross-map mirrored OpenBoundInterfaceMessage should be allowed.");
            Assert.That(controllerOpenAttempted, Is.True,
                "The controller's initial OpenBoundInterfaceMessage must be validated.");
            Assert.That(controllerUiWasOpenAtAttempt, Is.False,
                "The controller UI must still be closed when its initial open is validated.");
            Assert.That(interactionRangeAtAttempt, Is.Zero,
                "The initial open must exercise the cross-map zero-range accessibility path.");
            Assert.That(controllerAccessibilityChecked, Is.True,
                "The initial open must run the controller accessibility override.");
            Assert.That(controllerAccessibilityHandled, Is.True,
                "The remote-control accessibility override must handle the initial open.");
            Assert.That(controllerAccessible, Is.True,
                "The remote-control accessibility override must allow the initial open.");
            await Pair.RunUntilSynced();
            await Client.WaitAssertion(() =>
            {
                var clientEntities = Client.ResolveDependency<IEntityManager>();
                var clientUi = Client.System<SharedUserInterfaceSystem>();
                var clientTarget = clientEntities.GetEntity(targetNet);
                var clientUser = clientEntities.GetEntity(userNet);
                Assert.That(clientUi.IsUiOpen(clientTarget, key, clientUser), Is.True);
            });

            await Server.WaitAssertion(() =>
            {
                var ui = Server.System<SharedUserInterfaceSystem>();
                Assert.That(ui.IsUiOpen(target, key, user), Is.True);
                var transform = Server.System<SharedTransformSystem>();
                transform.SetCoordinates(target, new EntityCoordinates(map!.Value, 0, 0));
                Assert.That(Server.System<SharedInteractionSystem>().CanAccess(user, target), Is.True,
                    "The target must be uncontained for the later range-only message checks.");
                transform.SetCoordinates(remote, new EntityCoordinates(map!.Value, 10, 0));

                var message = new BorgSelectSubtypeMessage(new ProtoId<BorgTypePrototype>("generic"), null)
                {
                    Actor = user,
                };
                ui.RaiseUiMessage(target, key, message);

                Assert.That(SEntMan.GetComponent<BorgSwitchableTypeComponent>(target).SelectedBorgType,
                    Is.Null, "Out-of-range remote UI messages should be rejected.");

                Server.System<SharedTransformSystem>().SetCoordinates(remote, new EntityCoordinates(map!.Value, 1, 0));
                var validMessage = new BorgSelectSubtypeMessage(new ProtoId<BorgTypePrototype>("generic"), null)
                {
                    Actor = user
                };
                ui.RaiseUiMessage(target, key, validMessage);

                Assert.That(SEntMan.GetComponent<BorgSwitchableTypeComponent>(target).SelectedBorgType,
                    Is.EqualTo(new ProtoId<BorgTypePrototype>("generic")),
                    "An in-range remote UI message should be accepted.");
                Assert.That(ui.IsUiOpen(target, key, user), Is.False);
                Assert.That(ui.GetUiRange(target, key), Is.EqualTo(2f));
            });
        }
        finally
        {
            await Server.WaitPost(() =>
            {
                if (session is not null)
                {
                    var playerManager = Server.ResolveDependency<IPlayerManager>();
                    playerManager.SetAttachedEntity(session, previousAttachedEntity);
                }

                if (map is { } mapUid && !SEntMan.Deleted(mapUid))
                    SEntMan.DeleteEntity(mapUid);

                if (controllerMap is { } controllerMapUid && !SEntMan.Deleted(controllerMapUid))
                    SEntMan.DeleteEntity(controllerMapUid);
            });
        }
    }

    [TestCase(1, false, false, true)]
    [TestCase(10, false, false, false)]
    [TestCase(1, true, false, false)]
    [TestCase(1, false, true, false)]
    public async Task RemotePickupEnforcesRangeAccessAndPickupBlockers(
        int distance, bool remoteBodyDead, bool targetHeldByOther, bool expectedPickup)
    {
        var testMap = await Pair.CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var remoteEntity = SEntMan.SpawnEntity("MobHuman", testMap.GridCoords);
            var itemCoordinates = new EntityCoordinates(testMap.Grid.Owner, distance, 0);
            var item = SEntMan.SpawnEntity("Wrench", itemCoordinates);
            var hands = Server.System<SharedHandsSystem>();
            EntityUid? holder = null;

            if (targetHeldByOther)
            {
                holder = SEntMan.SpawnEntity("MobHuman", itemCoordinates);
                Assert.That(hands.TryPickupAnyHand(holder.Value, item), Is.True);
            }

            if (remoteBodyDead)
                Server.System<MobStateSystem>().ChangeMobState(remoteEntity, MobState.Dead);

            var controllerCoordinates = new EntityCoordinates(testMap.Grid.Owner, 100, 0);
            var controller = SEntMan.SpawnEntity(null, controllerCoordinates);
            var consoleUid = SEntMan.SpawnEntity("RemoteControlConsole", controllerCoordinates);
            var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
            console.RemoteBrain = remoteEntity;
            SetTestController(consoleUid, console, controller);
            console.Users.Add(controller);

            SEntMan.EventBus.RaiseLocalEvent(consoleUid, new RemoteControlInteractionMessage
            {
                Actor = controller,
                Entity = SEntMan.GetNetEntity(consoleUid),
                UiKey = RemoteControlUIKey.Key,
                Coordinates = SEntMan.GetNetCoordinates(SEntMan.GetComponent<TransformComponent>(item).Coordinates),
                Target = SEntMan.GetNetEntity(item),
            });

            Assert.That(hands.EnumerateHeld(remoteEntity).Contains(item), Is.EqualTo(expectedPickup));
            if (holder is { } holderEntity)
                Assert.That(hands.EnumerateHeld(holderEntity).Contains(item), Is.EqualTo(!expectedPickup));
        });
    }

    [Test]
    public async Task RemoteThrowThrowsHeldItemAtCursor()
    {
        var testMap = await Pair.CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var remoteEntity = SEntMan.SpawnEntity("MobHuman", testMap.GridCoords);
            var item = SEntMan.SpawnEntity("Wrench", testMap.GridCoords);
            var hands = Server.System<SharedHandsSystem>();
            Assert.That(hands.TryPickupAnyHand(remoteEntity, item), Is.True);

            var controllerCoordinates = new EntityCoordinates(testMap.Grid.Owner, 100, 0);
            var controller = SEntMan.SpawnEntity(null, controllerCoordinates);
            var consoleUid = SEntMan.SpawnEntity("RemoteControlConsole", controllerCoordinates);
            var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
            console.RemoteBrain = remoteEntity;
            SetTestController(consoleUid, console, controller);
            console.Users.Add(controller);

            SEntMan.EventBus.RaiseLocalEvent(consoleUid, new RemoteControlInteractionMessage
            {
                Actor = controller,
                Entity = SEntMan.GetNetEntity(consoleUid),
                UiKey = RemoteControlUIKey.Key,
                Coordinates = SEntMan.GetNetCoordinates(new EntityCoordinates(testMap.Grid.Owner, 5, 0)),
                Action = RemoteControlInteractionAction.Throw,
            });

            Assert.That(hands.EnumerateHeld(remoteEntity).Contains(item), Is.False);
            Assert.That(SEntMan.HasComponent<ThrownItemComponent>(item), Is.True);
        });
    }

    [Test]
    public async Task RemoteWirecutterOpensAndUsesWireUi()
    {
        var testMap = await Pair.CreateTestMap();
        IPlayerManager playerManager = null!;
        ICommonSession session = null!;
        EntityUid? previousAttachedEntity = null;
        EntityUid controller = default;
        EntityUid remoteEntity = default;
        EntityUid target = default;
        EntityUid consoleUid = default;
        var hasAttachedSession = false;

        try
        {
            await Server.WaitAssertion(() =>
            {
                var coordinates = testMap.Grid.Owner;
                remoteEntity = SEntMan.SpawnEntity("MobHuman", new EntityCoordinates(coordinates, 0, 0));
                var wirecutter = SEntMan.SpawnEntity("Wirecutter", new EntityCoordinates(coordinates, 0, 0));
                target = SEntMan.SpawnEntity("AirlockEngineering", new EntityCoordinates(coordinates, 1, 0));
                controller = SEntMan.SpawnEntity("MobHuman", new EntityCoordinates(coordinates, 100, 0));
                consoleUid = SEntMan.SpawnEntity("RemoteControlConsole", new EntityCoordinates(coordinates, 100, 0));

                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                console.RemoteBrain = remoteEntity;
                console.Users.Add(controller);
                SetTestController(consoleUid, console, controller);

                playerManager = Server.ResolveDependency<IPlayerManager>();
                session = playerManager.Sessions.Single();
                previousAttachedEntity = session.AttachedEntity;
                Assert.That(playerManager.SetAttachedEntity(session, controller), Is.True);
                hasAttachedSession = true;

                Assert.That(Server.System<SharedHandsSystem>().TryPickupAnyHand(remoteEntity, wirecutter), Is.True);
            });

            await Server.WaitRunTicks(1);
            await Server.WaitAssertion(() =>
            {
                var wiresSystem = Server.System<WiresSystem>();
                var panel = SEntMan.GetComponent<WiresPanelComponent>(target);
                Assert.That(wiresSystem.TogglePanel(target, panel, true, remoteEntity), Is.True);

                var ui = Server.System<SharedUserInterfaceSystem>();
                SEntMan.EventBus.RaiseLocalEvent(consoleUid, new RemoteControlInteractionMessage
                {
                    Actor = controller,
                    Entity = SEntMan.GetNetEntity(consoleUid),
                    UiKey = RemoteControlUIKey.Key,
                    Coordinates = SEntMan.GetNetCoordinates(SEntMan.GetComponent<TransformComponent>(target).Coordinates),
                    Target = SEntMan.GetNetEntity(target),
                    Action = RemoteControlInteractionAction.Interact,
                });

                Assert.That(ui.IsUiOpen(target, WiresUiKey.Key, remoteEntity), Is.True,
                    "The remote interaction should open the wires UI for the controlled body.");
            });

            await Server.WaitRunTicks(1);
            await Server.WaitAssertion(() =>
            {
                var ui = Server.System<SharedUserInterfaceSystem>();
                Assert.That(ui.IsUiOpen(target, WiresUiKey.Key, controller), Is.True,
                    "The remote wires UI should be mirrored to the controller.");

                var wires = SEntMan.GetComponent<WiresComponent>(target);
                Assert.That(wires.WiresList, Is.Not.Empty);
                var wire = wires.WiresList[0];
                Assert.That(wire.IsCut, Is.False);

                ui.RaiseUiMessage(target, WiresUiKey.Key, new WiresActionMessage(wire.Id, WiresAction.Cut)
                {
                    Actor = controller,
                    Entity = SEntMan.GetNetEntity(target),
                    UiKey = WiresUiKey.Key,
                });

                Assert.That(wire.IsCut, Is.True,
                    "Wire actions from the mirrored UI should use the controlled body's held tool.");
            });
        }
        finally
        {
            if (playerManager is not null && session is not null)
            {
                await Server.WaitPost(() =>
                {
                    if (hasAttachedSession)
                        playerManager.SetAttachedEntity(session, previousAttachedEntity);
                });
            }
        }
    }

    [TestCase("Wrench", false)]
    [TestCase("ClothingEyesGlasses", true)]
    public async Task RemoteEquipValidatesSlotCompatibility(string itemPrototype, bool expectedEquip)
    {
        var testMap = await Pair.CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var remoteEntity = SEntMan.SpawnEntity("MobHuman", testMap.GridCoords);
            var item = SEntMan.SpawnEntity(itemPrototype, testMap.GridCoords);
            var hands = Server.System<SharedHandsSystem>();
            Assert.That(hands.TryPickupAnyHand(remoteEntity, item), Is.True);

            var controller = SEntMan.SpawnEntity(null, testMap.GridCoords);
            var consoleUid = SEntMan.SpawnEntity("RemoteControlConsole", testMap.GridCoords);
            var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
            console.RemoteBrain = remoteEntity;
            SetTestController(consoleUid, console, controller);
            console.Users.Add(controller);

            SEntMan.EventBus.RaiseLocalEvent(consoleUid, new RemoteControlInventoryMessage
            {
                Actor = controller,
                Entity = SEntMan.GetNetEntity(consoleUid),
                UiKey = RemoteControlUIKey.Key,
                Slot = "eyes",
                Action = RemoteControlInventoryAction.UseSlot,
            });

            var inventory = Server.System<InventorySystem>();
            var equipped = inventory.TryGetSlotEntity(remoteEntity, "eyes", out var equippedItem);
            Assert.That(equipped, Is.EqualTo(expectedEquip));
            if (expectedEquip)
                Assert.That(equippedItem, Is.EqualTo(item));

            Assert.That(hands.EnumerateHeld(remoteEntity).Contains(item), Is.EqualTo(!expectedEquip));
        });
    }

    [Test]
    public async Task OutOfRangeRemoteUiUsesLocalRangeCheck()
    {
        await Server.WaitAssertion(() =>
        {
            var mapSystem = Server.System<SharedMapSystem>();
            var ui = Server.System<SharedUserInterfaceSystem>();
            var map = mapSystem.CreateMap(out var mapId);

            try
            {
                var coordinates = new MapCoordinates(0, 0, mapId);
                var target = SEntMan.SpawnEntity("RemoteControlRangeTestUi", coordinates);
                var user = SEntMan.SpawnEntity(null, coordinates);
                var remoteEntity = SEntMan.SpawnEntity(null, new MapCoordinates(10, 0, mapId));
                var consoleUid = SEntMan.SpawnEntity(null, coordinates);
                var console = SEntMan.AddComponent<RemoteControlConsoleComponent>(consoleUid);
                console.RemoteBrain = remoteEntity;
                SetTestController(consoleUid, console, user);

                var key = BorgSwitchableTypeUiKey.SelectBorgType;
                ui.OpenUi(target, key, user);
                Assert.That(ui.IsUiOpen(target, key, user), Is.True);
            }
            finally
            {
                SEntMan.DeleteEntity(map);
            }
        });
    }

    [Test]
    public async Task ReleasingRemoteControlClosesBorgTypeUiAndAllowsReopening()
    {
        await Server.WaitAssertion(() =>
        {
            var mapSystem = Server.System<SharedMapSystem>();
            var ui = Server.System<SharedUserInterfaceSystem>();
            var map = mapSystem.CreateMap(out var mapId);

            try
            {
                var coordinates = new MapCoordinates(0, 0, mapId);
                var remoteEntity = SEntMan.SpawnEntity("RemoteControlRangeTestUi", coordinates);
                var consoleUid = SEntMan.SpawnEntity("RemoteControlConsole", coordinates);
                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                var user = SEntMan.SpawnEntity(null, coordinates);
                console.RemoteBrain = remoteEntity;
                SetTestController(consoleUid, console, user);
                console.Users.Add(user);

                var selectTypeKey = BorgSwitchableTypeUiKey.SelectBorgType;
                var remoteControlKey = RemoteControlUIKey.Key;
                ui.OpenUi(remoteEntity, selectTypeKey, user);
                Assert.That(ui.IsUiOpen(remoteEntity, selectTypeKey, user), Is.True);

                SEntMan.EventBus.RaiseLocalEvent(consoleUid,
                    new BoundUIClosedEvent(remoteControlKey, consoleUid, user));
                Assert.That(console.Controller, Is.Null);
                Assert.That(ui.IsUiOpen(remoteEntity, selectTypeKey, user), Is.False);

                console.Users.Add(user);
                SetTestController(consoleUid, console, user);
                ui.OpenUi(remoteEntity, selectTypeKey, user);
                Assert.That(ui.IsUiOpen(remoteEntity, selectTypeKey, user), Is.True);
            }
            finally
            {
                SEntMan.DeleteEntity(map);
            }
        });
    }

    [Test]
    public async Task ReleasingRemoteControlClosesMirroredUisAndPreservesExistingRelay()
    {
        IPlayerManager playerManager = default!;
        ICommonSession session = default!;
        EntityUid? previousAttachedEntity = null;
        EntityUid? map = null;
        EntityUid target = default;
        EntityUid remote = default;
        EntityUid controller = default;
        EntityUid consoleUid = default;
        EntityUid existingRelay = default;
        var hasAttachedSession = false;
        var uiKey = BorgSwitchableTypeUiKey.SelectBorgType;

        try
        {
            await Server.WaitAssertion(() =>
            {
                playerManager = Server.ResolveDependency<IPlayerManager>();
                session = playerManager.Sessions.Single();
                previousAttachedEntity = session.AttachedEntity;

                map = Server.System<SharedMapSystem>().CreateMap(out var mapId);
                target = SEntMan.SpawnEntity("RemoteControlRangeTestUi", new MapCoordinates(1, 0, mapId));
                SEntMan.AddComponent<BorgSwitchableTypeComponent>(target);
                remote = SEntMan.SpawnEntity("MobHuman", new MapCoordinates(0, 0, mapId));
                controller = SEntMan.SpawnEntity("MobHuman", new MapCoordinates(100, 0, mapId));
                existingRelay = SEntMan.SpawnEntity(null, new MapCoordinates(100, 0, mapId));
                Assert.That(playerManager.SetAttachedEntity(session, controller), Is.True);
                hasAttachedSession = true;
                Server.System<SharedMoverController>().SetRelay(controller, existingRelay);

                consoleUid = SEntMan.SpawnEntity("RemoteControlConsole", new MapCoordinates(100, 0, mapId));
                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                console.RemoteBrain = remote;
                console.Users.Add(controller);
                SetTestController(consoleUid, console, controller);

                var inRangeCheck = new RemoteControlInteractionCheckEvent(controller, target);
                SEntMan.EventBus.RaiseEvent(EventSource.Local, ref inRangeCheck);
                Assert.That(inRangeCheck.Allowed, Is.True,
                    "Remote interaction range should be evaluated from the controlled entity.");

                var outOfRangeTarget = SEntMan.SpawnEntity(null, new MapCoordinates(10, 0, mapId));
                var outOfRangeCheck = new RemoteControlInteractionCheckEvent(controller, outOfRangeTarget);
                SEntMan.EventBus.RaiseEvent(EventSource.Local, ref outOfRangeCheck);
                Assert.That(outOfRangeCheck.Allowed, Is.False);

                Server.System<SharedUserInterfaceSystem>().OpenUi(target, uiKey, remote);
            });

            await Server.WaitRunTicks(1);
            await Server.WaitAssertion(() =>
            {
                var ui = Server.System<SharedUserInterfaceSystem>();
                Assert.That(ui.IsUiOpen(target, uiKey, controller), Is.True);

                SEntMan.EventBus.RaiseLocalEvent(consoleUid,
                    new BoundUIClosedEvent(RemoteControlUIKey.Key, consoleUid, controller));

                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                Assert.That(console.Controller, Is.Null);
                Assert.That(ui.IsUiOpen(target, uiKey, controller), Is.False);
                Assert.That(ui.IsUiOpen(target, uiKey, remote), Is.False);
                Assert.That(SEntMan.GetComponent<RelayInputMoverComponent>(controller).RelayEntity,
                    Is.EqualTo(existingRelay));

                Assert.DoesNotThrow(() => ui.OpenUi(target, uiKey, controller));
                Assert.That(ui.IsUiOpen(target, uiKey, controller), Is.False,
                    "A released controller must not retain the remote UI range override.");
            });
        }
        finally
        {
            await Server.WaitPost(() =>
            {
                if (hasAttachedSession)
                    playerManager.SetAttachedEntity(session, previousAttachedEntity);

                if (map is { } mapUid && !SEntMan.Deleted(mapUid))
                    SEntMan.DeleteEntity(mapUid);
            });
        }
    }

    [Test]
    public async Task BorgTypeChangeRefreshesAllConnectedConsoleStates()
    {
        EntityUid? map = null;
        EntityUid? chassis = null;
        EntityUid? brain = null;
        EntityUid controller = default;
        EntityUid observer = default;
        EntityUid consoleUid = default;
        EntityUid observerConsoleUid = default;
        NetEntity selectTypeAction = default;

        try
        {
            await Server.WaitAssertion(() =>
            {
                var mapSystem = Server.System<SharedMapSystem>();
                var containerSystem = Server.System<SharedContainerSystem>();
                var ui = Server.System<SharedUserInterfaceSystem>();
                map = mapSystem.CreateMap(out var mapId);
                var coordinates = new MapCoordinates(0, 0, mapId);
                controller = SEntMan.SpawnEntity(null, coordinates);
                observer = SEntMan.SpawnEntity(null, coordinates);
                chassis = SEntMan.SpawnEntity("BorgChassisSelectable", coordinates);
                brain = SEntMan.SpawnEntity("RemoteControlBrain", coordinates);
                var chassisUid = chassis.Value;
                var brainUid = brain.Value;
                var borg = SEntMan.GetComponent<BorgChassisComponent>(chassisUid);
                Assert.That(containerSystem.Insert(brainUid, borg.BrainContainer), Is.True);

                consoleUid = SEntMan.SpawnEntity("RemoteControlConsole", coordinates);
                observerConsoleUid = SEntMan.SpawnEntity("RemoteControlConsole", coordinates);
                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                var observerConsole = SEntMan.GetComponent<RemoteControlConsoleComponent>(observerConsoleUid);
                console.RemoteBrain = brainUid;
                SetTestController(consoleUid, console, controller);
                observerConsole.RemoteBrain = brainUid;
                SetTestController(observerConsoleUid, observerConsole, controller);

                SEntMan.EventBus.RaiseLocalEvent(consoleUid,
                    new BoundUIOpenedEvent(RemoteControlUIKey.Key, consoleUid, controller));
                SEntMan.EventBus.RaiseLocalEvent(consoleUid,
                    new BoundUIOpenedEvent(RemoteControlUIKey.Key, consoleUid, observer));
                SEntMan.EventBus.RaiseLocalEvent(observerConsoleUid,
                    new BoundUIOpenedEvent(RemoteControlUIKey.Key, observerConsoleUid, observer));
                SetTestController(observerConsoleUid, observerConsole, null);

                var switchable = SEntMan.GetComponent<BorgSwitchableTypeComponent>(chassisUid);
                Assert.That(switchable.SelectTypeAction, Is.Not.Null);
                selectTypeAction = SEntMan.GetNetEntity(switchable.SelectTypeAction!.Value);

                Assert.That(ui.TryGetUiState<RemoteControlConsoleBuiState>(
                    consoleUid, RemoteControlUIKey.Key, out var initialState), Is.True);
                Assert.That(initialState!.Actions, Does.Contain(selectTypeAction));
                Assert.That(ui.TryGetUiState<RemoteControlConsoleBuiState>(
                    observerConsoleUid, RemoteControlUIKey.Key, out var observerInitialState), Is.True);
                Assert.That(observerInitialState!.Actions, Is.EqualTo(initialState.Actions));

                var borgTypes = Server.System<BorgSwitchableTypeSystem>();
                Assert.That(borgTypes.TrySelectBorgType(
                    (chassisUid, switchable), new ProtoId<BorgTypePrototype>("generic")), Is.True);
            });

            await Server.WaitRunTicks(1);
            await Server.WaitAssertion(() =>
            {
                var ui = Server.System<SharedUserInterfaceSystem>();
                Assert.That(ui.TryGetUiState<RemoteControlConsoleBuiState>(
                    consoleUid, RemoteControlUIKey.Key, out var state), Is.True);
                Assert.That(ui.TryGetUiState<RemoteControlConsoleBuiState>(
                    observerConsoleUid, RemoteControlUIKey.Key, out var observerState), Is.True);
                Assert.That(state!.Actions, Does.Not.Contain(selectTypeAction));
                Assert.That(observerState!.Actions, Is.EqualTo(state.Actions));
                Assert.That(SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid).Users,
                    Does.Contain(controller));
                Assert.That(SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid).Users,
                    Does.Contain(observer));
                Assert.That(SEntMan.GetComponent<RemoteControlConsoleComponent>(observerConsoleUid).Users,
                    Does.Contain(observer));
            });
        }
        finally
        {
            if (map is { } mapUid)
            {
                await Server.WaitPost(() =>
                {
                    if (chassis is { } chassisUid
                        && brain is { } brainUid
                        && SEntMan.TryGetComponent<BorgChassisComponent>(chassisUid, out var borg))
                        Server.System<SharedContainerSystem>().Remove(brainUid, borg.BrainContainer);

                    SEntMan.DeleteEntity(mapUid);
                });
            }
        }
    }

    [Test]
    public async Task MechPilotRemoteControlHidesBorgModuleActionsAndHands()
    {
        EntityUid? map = null;
        EntityUid? mech = null;
        EntityUid? chassis = null;
        EntityUid? module = null;
        EntityUid? brain = null;
        EntityUid consoleUid = default;
        EntityUid controller = default;
        NetEntity moduleAction = default;

        try
        {
            await Server.WaitAssertion(() =>
            {
                var mapSystem = Server.System<SharedMapSystem>();
                map = mapSystem.CreateMap(out var mapId);
                var coordinates = new MapCoordinates(0, 0, mapId);
                mech = SEntMan.Spawn("MechRipleyFilled", coordinates);
                chassis = SEntMan.Spawn("BorgChassisSelectable", coordinates);
                module = SEntMan.Spawn("BorgModuleCable", coordinates);
                brain = SEntMan.Spawn("RemoteControlBrain", coordinates);
                consoleUid = SEntMan.Spawn("RemoteControlConsole", coordinates);
                controller = SEntMan.Spawn(null, coordinates);
            });

            await Server.WaitRunTicks(5);

            await Server.WaitAssertion(() =>
            {
                var chassisUid = chassis.Value;
                var moduleUid = module.Value;
                var brainUid = brain.Value;
                var mechUid = mech.Value;
                var containerSystem = Server.System<SharedContainerSystem>();
                var borg = SEntMan.GetComponent<BorgChassisComponent>(chassisUid);
                var borgSystem = Server.System<BorgSystem>();

                Assert.That(containerSystem.Insert(moduleUid, borg.ModuleContainer), Is.True);
                borgSystem.SetActive((chassisUid, borg), true);

                var selectable = SEntMan.GetComponent<SelectableBorgModuleComponent>(moduleUid);
                Assert.That(selectable.ModuleSwapActionEntity, Is.Not.Null);
                moduleAction = SEntMan.GetNetEntity(selectable.ModuleSwapActionEntity!.Value);

                Assert.That(containerSystem.Insert(brainUid, borg.BrainContainer), Is.True);

                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                console.RemoteBrain = brainUid;
                console.BorgActivatedByRemote = true;
                SetTestController(consoleUid, console, controller);
                SEntMan.EventBus.RaiseLocalEvent(consoleUid,
                    new BoundUIOpenedEvent(RemoteControlUIKey.Key, consoleUid, controller));

                var ui = Server.System<SharedUserInterfaceSystem>();
                Assert.That(ui.TryGetUiState<RemoteControlConsoleBuiState>(
                    consoleUid, RemoteControlUIKey.Key, out var initialState), Is.True);
                Assert.That(initialState!.Actions, Does.Contain(moduleAction));
                Assert.That(initialState.Hands, Is.Not.Empty);
                Assert.That(borg.SelectedModule, Is.EqualTo(moduleUid));
                Assert.That(Server.System<VehicleSystem>().TryEnter(mechUid, chassisUid), Is.True);
            });

            await Server.WaitRunTicks(1);
            await Server.WaitAssertion(() =>
            {
                var chassisUid = chassis!.Value;
                var borg = SEntMan.GetComponent<BorgChassisComponent>(chassisUid);
                var ui = Server.System<SharedUserInterfaceSystem>();

                Assert.That(SEntMan.HasComponent<MechPilotComponent>(chassisUid), Is.True);
                Assert.That(borg.SelectedModule, Is.Null);
                Assert.That(borg.SelectedModuleBeforeMech, Is.EqualTo(module));
                Assert.That(ui.TryGetUiState<RemoteControlConsoleBuiState>(
                    consoleUid, RemoteControlUIKey.Key, out var pilotingState), Is.True);
                Assert.That(pilotingState!.Actions, Does.Not.Contain(moduleAction));
                Assert.That(pilotingState.Hands, Is.Empty);

                Assert.That(Server.System<VehicleSystem>().TryExit(mech.Value), Is.True);
            });

            await Server.WaitRunTicks(2);
            await Server.WaitAssertion(() =>
            {
                var chassisUid = chassis!.Value;
                var borg = SEntMan.GetComponent<BorgChassisComponent>(chassisUid);
                var ui = Server.System<SharedUserInterfaceSystem>();

                Assert.That(SEntMan.HasComponent<MechPilotComponent>(chassisUid), Is.False);
                Assert.That(borg.SelectedModule, Is.EqualTo(module));
                Assert.That(borg.SelectedModuleBeforeMech, Is.Null);
                Assert.That(ui.TryGetUiState<RemoteControlConsoleBuiState>(
                    consoleUid, RemoteControlUIKey.Key, out var exitedState), Is.True);
                Assert.That(exitedState!.Actions, Does.Contain(moduleAction));
                Assert.That(exitedState.Hands, Is.Not.Empty);
            });
        }
        finally
        {
            if (map is { } mapUid)
            {
                await Server.WaitPost(() =>
                {
                    if (chassis is { } chassisUid
                        && brain is { } brainUid
                        && SEntMan.TryGetComponent<BorgChassisComponent>(chassisUid, out var borg))
                    {
                        Server.System<SharedContainerSystem>().Remove(brainUid, borg.BrainContainer);
                    }

                    SEntMan.DeleteEntity(mapUid);
                });
            }
        }
    }

    [Test]
    public async Task RemoteControlPowerPrototypesHaveExpectedValues() => await Server.WaitAssertion(() =>
    {
        var mapSystem = Server.System<SharedMapSystem>();
        var map = mapSystem.CreateMap(out var mapId);

        try
        {
            var coordinates = new MapCoordinates(0, 0, mapId);
            var handheld = SEntMan.SpawnEntity("HandheldRemoteControl", coordinates);
            var antagHandheld = SEntMan.SpawnEntity("HandheldRemoteControlAntag", coordinates);
            var antagMindHandheld = SEntMan.SpawnEntity("HandheldRemoteControlAntagMind", coordinates);
            var toyRemote = SEntMan.Spawn("HandheldRemoteControlToy", coordinates);
            var computer = SEntMan.SpawnEntity("RemoteControlConsole", coordinates);
            var playerAi = SEntMan.SpawnEntity("AiHeld", coordinates);

            Assert.That(SEntMan.GetComponent<RemoteControlConsoleComponent>(handheld).RemoteControlPower,
                Is.EqualTo(10));
            Assert.That(SEntMan.GetComponent<RemoteControlConsoleComponent>(antagHandheld).RemoteControlPower,
                Is.EqualTo(20));
            Assert.That(SEntMan.GetComponent<RemoteControlConsoleComponent>(antagMindHandheld).RemoteControlPower,
                Is.EqualTo(51));
            Assert.That(SEntMan.GetComponent<RemoteControlConsoleComponent>(toyRemote).RemoteControlPower,
                Is.EqualTo(5));
            Assert.That(SEntMan.GetComponent<RemoteControlConsoleComponent>(computer).RemoteControlPower,
                Is.EqualTo(15));
            Assert.That(SEntMan.GetComponent<RemoteControlConsoleComponent>(playerAi).RemoteControlPower,
                Is.EqualTo(21));
        }
        finally
        {
            SEntMan.DeleteEntity(map);
        }
    });

    [TestCase("PlushieRouny")]
    [TestCase("PlushieFlox")]
    public async Task AiRemoteControlCanTargetRemoteControlBrainEntities(string plushiePrototype) =>
        await Server.WaitAssertion(() =>
        {
            var mapSystem = Server.System<SharedMapSystem>();
            var playerManager = Server.ResolveDependency<IPlayerManager>();
            var session = playerManager.Sessions.Single();
            var previousAttachedEntity = session.AttachedEntity;
            var map = mapSystem.CreateMap(out var mapId);

            try
            {
                var coordinates = new MapCoordinates(0, 0, mapId);
                var ai = SEntMan.SpawnEntity("RemoteControlTestAi", coordinates);
                var plushie = SEntMan.SpawnEntity(plushiePrototype, coordinates);
                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(ai);
                var brain = SEntMan.GetComponent<RemoteControlBrainComponent>(plushie);
                console.Users.Add(ai);
                Assert.That(playerManager.SetAttachedEntity(session, ai), Is.True);

                var remoteControl = new AIRemoteControlActionEvent
                {
                    Target = plushie,
                    Performer = ai
                };
                SEntMan.EventBus.RaiseLocalEvent(ai, remoteControl);

                Assert.That(remoteControl.Handled, Is.True);
                Assert.That(console.RemoteBrain, Is.EqualTo(plushie));
                Assert.That(console.Channel, Is.EqualTo(brain.Channel));
                Assert.That(console.Controller, Is.EqualTo(ai));
                Assert.That(SEntMan.GetComponent<RelayInputMoverComponent>(ai).RelayEntity, Is.EqualTo(plushie));
            }
            finally
            {
                playerManager.SetAttachedEntity(session, previousAttachedEntity);
                SEntMan.DeleteEntity(map);
            }
        });

    [TestCase(10, false)]
    [TestCase(50, false)]
    [TestCase(51, true)]
    public async Task PossessedEntityRequiresHigherRemoteControlPower(int remoteControlPower, bool expectedToControl) =>
        await Server.WaitAssertion(() =>
        {
            var mapSystem = Server.System<SharedMapSystem>();
            var playerManager = Server.ResolveDependency<IPlayerManager>();
            var session = playerManager.Sessions.Single();
            var previousAttachedEntity = session.AttachedEntity;
            var map = mapSystem.CreateMap(out var mapId);

            try
            {
                var coordinates = new MapCoordinates(0, 0, mapId);
                var containerSystem = Server.System<SharedContainerSystem>();
                var remoteEntity = SEntMan.SpawnEntity("BorgChassisGeneric", coordinates);
                var borg = SEntMan.GetComponent<BorgChassisComponent>(remoteEntity);
                var brain = SEntMan.SpawnEntity("RemoteControlBrain", coordinates);
                Assert.That(containerSystem.Insert(brain, borg.BrainContainer), Is.True);
                Assert.That(playerManager.SetAttachedEntity(session, remoteEntity), Is.True);

                var consoleUid = SEntMan.SpawnEntity(
                    remoteControlPower == 51 ? "RemoteControlHighPowerTestConsole" : "RemoteControlConsole",
                    coordinates);
                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                Assert.That(console.RemoteControlPower, Is.EqualTo(remoteControlPower == 51 ? 51 : 15));
                if (remoteControlPower != 51)
                    console.RemoteControlPower = remoteControlPower;
                Assert.That(console.RemoteControlPower, Is.EqualTo(remoteControlPower));
                console.RemoteBrain = brain;

                var controller = SEntMan.SpawnEntity(null, coordinates);
                SEntMan.EventBus.RaiseLocalEvent(consoleUid,
                    new BoundUIOpenedEvent(RemoteControlUIKey.Key, consoleUid, controller));

                Assert.That(console.Controller, Is.EqualTo(expectedToControl ? (EntityUid?) controller : null));
                Assert.That(SEntMan.HasComponent<RelayInputMoverComponent>(controller), Is.EqualTo(expectedToControl));
                if (expectedToControl)
                    Assert.That(SEntMan.GetComponent<RelayInputMoverComponent>(controller).RelayEntity,
                        Is.EqualTo(remoteEntity));

            }
            finally
            {
                playerManager.SetAttachedEntity(session, previousAttachedEntity);
                SEntMan.DeleteEntity(map);
            }
        });

    [TestCase(10, false)]
    [TestCase(50, false)]
    [TestCase(51, true)]
    public async Task PlayerPossessionTakesOverUnlessRemotePowerIsHigher(
        int remoteControlPower,
        bool expectedToRemainInControl) =>
        await Server.WaitAssertion(() =>
        {
            var mapSystem = Server.System<SharedMapSystem>();
            var remoteControl = Server.System<RemoteControlConsoleSystem>();
            var playerManager = Server.ResolveDependency<IPlayerManager>();
            var session = playerManager.Sessions.Single();
            var previousAttachedEntity = session.AttachedEntity;
            var map = mapSystem.CreateMap(out var mapId);

            try
            {
                var coordinates = new MapCoordinates(0, 0, mapId);
                var containerSystem = Server.System<SharedContainerSystem>();
                var remoteEntity = SEntMan.SpawnEntity("BorgChassisGeneric", coordinates);
                var borg = SEntMan.GetComponent<BorgChassisComponent>(remoteEntity);
                var brain = SEntMan.SpawnEntity("RemoteControlBrain", coordinates);
                Assert.That(containerSystem.Insert(brain, borg.BrainContainer), Is.True);
                var consoleUid = SEntMan.SpawnEntity(
                    remoteControlPower == 51 ? "RemoteControlHighPowerTestConsole" : "RemoteControlConsole",
                    coordinates);
                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                Assert.That(console.RemoteControlPower, Is.EqualTo(remoteControlPower == 51 ? 51 : 15));
                if (remoteControlPower != 51)
                    console.RemoteControlPower = remoteControlPower;
                Assert.That(console.RemoteControlPower, Is.EqualTo(remoteControlPower));
                console.RemoteBrain = brain;

                var controller = SEntMan.SpawnEntity(null, coordinates);
                SEntMan.EventBus.RaiseLocalEvent(consoleUid,
                    new BoundUIOpenedEvent(RemoteControlUIKey.Key, consoleUid, controller));
                Assert.That(console.Controller, Is.EqualTo(controller));
                Assert.That(SEntMan.GetComponent<RelayInputMoverComponent>(controller).RelayEntity,
                    Is.EqualTo(remoteEntity));

                Assert.That(playerManager.SetAttachedEntity(session, remoteEntity), Is.True);
                Assert.That(console.Controller,
                    Is.EqualTo(expectedToRemainInControl ? (EntityUid?) controller : null));
                Assert.That(SEntMan.HasComponent<RelayInputMoverComponent>(controller),
                    Is.EqualTo(expectedToRemainInControl));
                Assert.That(remoteControl.TryGetControlledEntity(controller, out var controlledEntity),
                    Is.EqualTo(expectedToRemainInControl));
                if (expectedToRemainInControl)
                    Assert.That(controlledEntity, Is.EqualTo(remoteEntity));
            }
            finally
            {
                playerManager.SetAttachedEntity(session, previousAttachedEntity);
                SEntMan.DeleteEntity(map);
            }
        });

    [TestCase(9, false)]
    [TestCase(10, false)]
    [TestCase(11, true)]
    public async Task RemoteControlTakeoverRequiresHigherPower(int takeoverPower, bool expectedToTakeOver) =>
        await Server.WaitAssertion(() =>
        {
            var mapSystem = Server.System<SharedMapSystem>();
            var ui = Server.System<SharedUserInterfaceSystem>();
            var remoteControl = Server.System<RemoteControlConsoleSystem>();
            var map = mapSystem.CreateMap(out var mapId);

            try
            {
                var coordinates = new MapCoordinates(0, 0, mapId);
                var containerSystem = Server.System<SharedContainerSystem>();
                var remoteEntity = SEntMan.SpawnEntity("BorgChassisGeneric", coordinates);
                var borg = SEntMan.GetComponent<BorgChassisComponent>(remoteEntity);
                var brain = SEntMan.SpawnEntity("RemoteControlBrain", coordinates);
                Assert.That(containerSystem.Insert(brain, borg.BrainContainer), Is.True);
                var currentConsoleUid = SEntMan.SpawnEntity("RemoteControlConsole", coordinates);
                var currentConsole = SEntMan.GetComponent<RemoteControlConsoleComponent>(currentConsoleUid);
                currentConsole.RemoteControlPower = 10;
                var currentController = SEntMan.SpawnEntity(null, coordinates);
                currentConsole.RemoteBrain = brain;
                SetTestController(currentConsoleUid, currentConsole, currentController);
                currentConsole.Users.Add(currentController);

                var takeoverConsoleUid = SEntMan.SpawnEntity("RemoteControlConsole", coordinates);
                var takeoverConsole = SEntMan.GetComponent<RemoteControlConsoleComponent>(takeoverConsoleUid);
                takeoverConsole.RemoteControlPower = takeoverPower;
                takeoverConsole.RemoteBrain = brain;
                var takeoverController = SEntMan.SpawnEntity(null, coordinates);

                SEntMan.EventBus.RaiseLocalEvent(takeoverConsoleUid,
                    new BoundUIOpenedEvent(RemoteControlUIKey.Key, takeoverConsoleUid, takeoverController));

                Assert.That(currentConsole.Controller,
                    Is.EqualTo(expectedToTakeOver ? (EntityUid?) null : currentController));
                Assert.That(takeoverConsole.Controller,
                    Is.EqualTo(expectedToTakeOver ? takeoverController : (EntityUid?) null));
                Assert.That(remoteControl.TryGetControlledEntity(currentController, out var currentRemote),
                    Is.EqualTo(!expectedToTakeOver));
                if (!expectedToTakeOver)
                    Assert.That(currentRemote, Is.EqualTo(remoteEntity));

                Assert.That(remoteControl.TryGetControlledEntity(takeoverController, out var takeoverRemote),
                    Is.EqualTo(expectedToTakeOver));
                if (expectedToTakeOver)
                    Assert.That(takeoverRemote, Is.EqualTo(remoteEntity));
            }
            finally
            {
                SEntMan.DeleteEntity(map);
            }
        });

    [Test]
    public async Task HigherPowerRemoteControlTakeoverPreservesBorgActivationAndOldUiClose() =>
        await Server.WaitAssertion(() =>
        {
            var mapSystem = Server.System<SharedMapSystem>();
            var containerSystem = Server.System<SharedContainerSystem>();
            var map = mapSystem.CreateMap(out var mapId);

            try
            {
                var coordinates = new MapCoordinates(0, 0, mapId);
                var chassisUid = SEntMan.SpawnEntity("BorgChassisGeneric", coordinates);
                var chassis = SEntMan.GetComponent<BorgChassisComponent>(chassisUid);
                var brain = SEntMan.SpawnEntity("RemoteControlBrain", coordinates);
                Assert.That(containerSystem.Insert(brain, chassis.BrainContainer), Is.True);
                Server.System<BorgSystem>().SetActive((chassisUid, chassis), true);

                var currentConsoleUid = SEntMan.SpawnEntity("RemoteControlConsole", coordinates);
                var currentConsole = SEntMan.GetComponent<RemoteControlConsoleComponent>(currentConsoleUid);
                var currentController = SEntMan.SpawnEntity(null, coordinates);
                currentConsole.RemoteBrain = brain;
                SetTestController(currentConsoleUid, currentConsole, currentController);
                currentConsole.Users.Add(currentController);
                currentConsole.BorgActivatedByRemote = true;

                var takeoverConsoleUid = SEntMan.SpawnEntity("RemoteControlHighPowerTestConsole", coordinates);
                var takeoverConsole = SEntMan.GetComponent<RemoteControlConsoleComponent>(takeoverConsoleUid);
                Assert.That(takeoverConsole.RemoteControlPower, Is.EqualTo(51));
                var takeoverController = SEntMan.SpawnEntity(null, coordinates);
                takeoverConsole.RemoteBrain = brain;

                SEntMan.EventBus.RaiseLocalEvent(takeoverConsoleUid,
                    new BoundUIOpenedEvent(RemoteControlUIKey.Key, takeoverConsoleUid, takeoverController));

                Assert.That(currentConsole.Controller, Is.Null);
                Assert.That(currentConsole.BorgActivatedByRemote, Is.False);
                Assert.That(takeoverConsole.Controller, Is.EqualTo(takeoverController));
                Assert.That(takeoverConsole.BorgActivatedByRemote, Is.True);
                Assert.That(chassis.Active, Is.True);
                var appearance = Server.System<SharedAppearanceSystem>();
                Assert.That(appearance.TryGetData<bool>(
                    chassisUid,
                    BorgVisualsStarlight.RemoteControlled,
                    out var remoteControlled), Is.True);
                Assert.That(remoteControlled, Is.True);

                SEntMan.EventBus.RaiseLocalEvent(currentConsoleUid,
                    new BoundUIClosedEvent(RemoteControlUIKey.Key, currentConsoleUid, currentController));

                Assert.That(takeoverConsole.Controller, Is.EqualTo(takeoverController));
                Assert.That(chassis.Active, Is.True);
                Assert.That(appearance.TryGetData<bool>(
                    chassisUid,
                    BorgVisualsStarlight.RemoteControlled,
                    out remoteControlled), Is.True);
                Assert.That(remoteControlled, Is.True);

                SEntMan.EventBus.RaiseLocalEvent(takeoverConsoleUid,
                    new BoundUIClosedEvent(RemoteControlUIKey.Key, takeoverConsoleUid, takeoverController));

                Assert.That(takeoverConsole.Controller, Is.Null);
                Assert.That(appearance.TryGetData<bool>(
                    chassisUid,
                    BorgVisualsStarlight.RemoteControlled,
                    out remoteControlled), Is.True);
                Assert.That(remoteControlled, Is.False);
            }
            finally
            {
                SEntMan.DeleteEntity(map);
            }
        });

    [Test]
    public async Task RemoteControlMirrorsSingleUserActivatableUi()
    {
        EntityUid? map = null;
        EntityUid scanner = default;
        EntityUid controller = default;
        Enum uiKey = default!;
        IPlayerManager playerManager = default!;
        EntityUid? previousAttachedEntity = null;

        try
        {
            await Server.WaitAssertion(() =>
            {
                playerManager = Server.ResolveDependency<IPlayerManager>();
                var session = playerManager.Sessions.Single();
                previousAttachedEntity = session.AttachedEntity;

                map = Server.System<SharedMapSystem>().CreateMap(out var mapId);
                var coordinates = new MapCoordinates(0, 0, mapId);

                scanner = SEntMan.SpawnEntity("HandHeldMassScannerBorg", coordinates);
                var activatable = SEntMan.GetComponent<ActivatableUIComponent>(scanner);
                uiKey = activatable.Key!;
                controller = SEntMan.SpawnEntity("MobHuman", coordinates);
                Assert.That(playerManager.SetAttachedEntity(session, controller), Is.True);

                var consoleUid = SEntMan.SpawnEntity("RemoteControlConsole", coordinates);
                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                console.RemoteBrain = scanner;
                SetTestController(consoleUid, console, controller);

                var remoteControl = Server.System<RemoteControlConsoleSystem>();
                Assert.That(remoteControl.TryGetControllerForRemoteEntity(scanner, out var popupRecipient), Is.True);
                Assert.That(popupRecipient, Is.EqualTo(controller));

                Server.System<ActivatableUISystem>().SetCurrentSingleUser(scanner, scanner, activatable);
                SEntMan.EventBus.RaiseLocalEvent(scanner, new BoundUIOpenedEvent(uiKey, scanner, scanner));

                Assert.That(activatable.CurrentSingleUser, Is.EqualTo(controller));
            });

            await Pair.RunTicksSync(1);

            await Server.WaitAssertion(() =>
            {
                Assert.That(Server.System<SharedUserInterfaceSystem>().IsUiOpen(scanner, uiKey, controller), Is.True);
                Assert.That(SEntMan.GetComponent<ActivatableUIComponent>(scanner).CurrentSingleUser,
                    Is.EqualTo(controller));
            });
        }
        finally
        {
            await Server.WaitPost(() =>
            {
                if (playerManager is not null)
                {
                    var session = playerManager.Sessions.Single();
                    playerManager.SetAttachedEntity(session, previousAttachedEntity);
                }

                if (map is { } mapUid)
                    SEntMan.DeleteEntity(mapUid);
            });
        }
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public async Task RemovingBrainPreservesConnection(bool controlling, bool previousRelay) =>
        await Server.WaitAssertion(() =>
        {
            var mapSystem = Server.System<SharedMapSystem>();
            var containerSystem = Server.System<SharedContainerSystem>();
            var mover = Server.System<SharedMoverController>();
            var remoteControl = Server.System<RemoteControlConsoleSystem>();
            var ui = Server.System<SharedUserInterfaceSystem>();
            var appearanceSystem = Server.System<SharedAppearanceSystem>();
            var map = mapSystem.CreateMap(out var mapId);
            var coordinates = new MapCoordinates(0, 0, mapId);

            try
            {
                var chassis = SEntMan.Spawn("BorgChassisGeneric", coordinates);
                var brain = SEntMan.Spawn("RemoteControlBrain", coordinates);
                var borg = SEntMan.GetComponent<BorgChassisComponent>(chassis);
                var brainAppearance = SEntMan.GetComponent<AppearanceComponent>(brain);
                Assert.That(containerSystem.Insert(brain, borg.BrainContainer), Is.True);

                var consoleUid = SEntMan.Spawn("RemoteControlConsole", coordinates);
                var console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                var observerConsoleUid = SEntMan.Spawn("RemoteControlConsole", coordinates);
                var observerConsole = SEntMan.GetComponent<RemoteControlConsoleComponent>(observerConsoleUid);
                var user = SEntMan.Spawn("MobHuman", coordinates);
                var originalRelay = SEntMan.Spawn(null, coordinates);
                console.RemoteBrain = brain;
                observerConsole.RemoteBrain = brain;
                observerConsole.Users.Add(user);

                if (controlling)
                {
                    if (previousRelay)
                        mover.SetRelay(user, originalRelay);

                    Assert.That(ui.TryOpenUi(consoleUid, RemoteControlUIKey.Key, user), Is.True);
                    Assert.That(console.Controller, Is.EqualTo(user));
                }
                else
                    console.Users.Add(user);

                Assert.That(containerSystem.Remove(brain, borg.BrainContainer), Is.True);
                appearanceSystem.SetData(brain, RemoteControlBrainVisuals.Connected, true, brainAppearance);

                Assert.Multiple(() =>
                {
                    Assert.That(console.RemoteBrain, Is.EqualTo(brain));
                    Assert.That(observerConsole.RemoteBrain, Is.EqualTo(brain));
                    Assert.That(console.Users, Does.Contain(user));
                    Assert.That(observerConsole.Users, Does.Contain(user));
                    Assert.That(console.Controller, Is.EqualTo(controlling ? user : (EntityUid?) null));
                    Assert.That(SEntMan.HasComponent<RemoteControlActiveComponent>(chassis), Is.False);
                    Assert.That(SEntMan.HasComponent<RemoteControlActiveComponent>(brain), Is.EqualTo(controlling));
                    Assert.That(console.PreviousRelayEntity, Is.Null);
                    Assert.That(remoteControl.TryGetControlledEntity(user, out var remote), Is.EqualTo(controlling));
                    if (controlling)
                        Assert.That(remote, Is.EqualTo(brain));

                    if (previousRelay)
                        Assert.That(SEntMan.GetComponent<RelayInputMoverComponent>(user).RelayEntity, Is.EqualTo(originalRelay));
                    else
                        Assert.That(SEntMan.HasComponent<RelayInputMoverComponent>(user), Is.False);

                    foreach (var uid in new[] { consoleUid, observerConsoleUid })
                    {
                        Assert.That(ui.TryGetUiState<RemoteControlConsoleBuiState>(uid, RemoteControlUIKey.Key, out var state), Is.True);
                        Assert.That(state!.Connected, Is.True);
                        Assert.That(state.RemoteEntity, Is.EqualTo(SEntMan.GetNetEntity(brain)));
                        Assert.That(state.Hands, Is.Empty);
                        Assert.That(state.Inventory, Is.Empty);
                    }
                });

                if (controlling)
                {
                    SEntMan.EventBus.RaiseLocalEvent(consoleUid,
                        new BoundUIClosedEvent(RemoteControlUIKey.Key, consoleUid, user));

                    Assert.That(console.Controller, Is.Null);
                    Assert.That(
                        appearanceSystem.TryGetData(
                            brain,
                            RemoteControlBrainVisuals.Connected,
                            out bool connected,
                            brainAppearance),
                        Is.True);
                    Assert.That(connected, Is.False);
                }
            }
            finally
            {
                SEntMan.DeleteEntity(map);
            }
        });

    [Test]
    public async Task RemotelyControlledBorgReactivatesWhenCellRecharges()
    {
        EntityUid? map = null;
        EntityUid chassisUid = default;
        EntityUid cellUid = default;
        BorgChassisComponent chassis = default!;
        BatteryComponent battery = default!;
        RemoteControlConsoleComponent console = default!;

        try
        {
            await Server.WaitAssertion(() =>
            {
                var mapSystem = Server.System<SharedMapSystem>();
                var containerSystem = Server.System<SharedContainerSystem>();
                var batterySystem = Server.System<BatterySystem>();
                var borgSystem = Server.System<BorgSystem>();
                map = mapSystem.CreateMap(out var mapId);
                var coordinates = new MapCoordinates(0, 0, mapId);

                chassisUid = SEntMan.SpawnEntity("BorgChassisGeneric", coordinates);
                chassis = SEntMan.GetComponent<BorgChassisComponent>(chassisUid);
                var brain = SEntMan.SpawnEntity("RemoteControlBrain", coordinates);
                Assert.That(containerSystem.Insert(brain, chassis.BrainContainer), Is.True);

                var controller = SEntMan.SpawnEntity(null, coordinates);
                var consoleUid = SEntMan.SpawnEntity("RemoteControlConsole", coordinates);
                console = SEntMan.GetComponent<RemoteControlConsoleComponent>(consoleUid);
                console.RemoteBrain = brain;
                SetTestController(consoleUid, console, controller);

                cellUid = SEntMan.SpawnEntity("PowerCellSmall", coordinates);
                battery = SEntMan.GetComponent<BatteryComponent>(cellUid);
                batterySystem.SetCharge((cellUid, battery), battery.MaxCharge);
                var cellSlot = SEntMan.GetComponent<ItemSlotsComponent>(chassisUid).Slots["cell_slot"];
                Assert.That(containerSystem.Insert(cellUid, cellSlot.ContainerSlot!), Is.True);

                Assert.That(borgSystem.TryActivate((chassisUid, chassis), allowRemoteControl: true), Is.True);
                console.BorgActivatedByRemote = true;
            });

            await Server.WaitAssertion(() =>
            {
                Server.System<BatterySystem>().SetCharge((cellUid, battery), 0f);
                Assert.That(chassis.Active, Is.False, "An empty cell should switch the borg off.");
                Server.System<BatterySystem>().SetCharge((cellUid, battery), 0.1f);
            });

            await Pair.RunTicksSync(1);
            await Server.WaitAssertion(() =>
                Assert.That(chassis.Active, Is.False, "The borg should remain off until the cell can supply its draw rate."));

            await Server.WaitAssertion(() =>
                Server.System<BatterySystem>().SetCharge((cellUid, battery), 1f));
            await Pair.RunTicksSync(1);

            await Server.WaitAssertion(() =>
            {
                Assert.That(chassis.Active, Is.True, "The remote controller should reactivate the borg after it has enough charge.");
                Assert.That(console.BorgActivatedByRemote, Is.True);
            });
        }
        finally
        {
            if (map is { } mapUid)
                await Server.WaitPost(() => SEntMan.DeleteEntity(mapUid));
        }
    }

    private void SetTestController(EntityUid consoleUid, RemoteControlConsoleComponent console, EntityUid? controller)
    {
        if (console.Controller is { } previous
            && SEntMan.TryGetComponent<RemoteControlControllerComponent>(previous, out var previousMapping))
        {
            previousMapping.Consoles.Remove(consoleUid);
            if (previousMapping.Consoles.Count == 0)
                SEntMan.RemoveComponent<RemoteControlControllerComponent>(previous);
        }

        console.Controller = controller;
        if (controller is not { } current)
            return;

        if (SEntMan.TryGetComponent<RemoteControlControllerComponent>(current, out var mapping))
            mapping.Consoles.Add(consoleUid);
        else
            SEntMan.AddComponent<RemoteControlControllerComponent>(current).Consoles.Add(consoleUid);
    }

    private sealed class RemoteControlUiOpenAttemptTestSystem : EntitySystem
    {
        private EntityUid Target;
        private EntityUid Controller;
        public bool ControllerOpenAttempted { get; private set; }
        public bool ControllerUiWasOpenAtAttempt { get; private set; }
        public float InteractionRangeAtAttempt { get; private set; }
        public bool ControllerAccessibilityChecked { get; private set; }
        public bool ControllerAccessibilityHandled { get; private set; }
        public bool ControllerAccessible { get; private set; }

        public override void Initialize()
        {
            base.Initialize();
            SubscribeLocalEvent<BoundUserInterfaceMessageAttempt>(OnBoundInterfaceMessageAttempt);
            SubscribeLocalEvent<BorgSwitchableTypeComponent, AccessibleOverrideEvent>(
                OnAccessibleOverride,
                after: [typeof(RemoteControlConsoleSystem)]);
        }

        public void Watch(EntityUid target, EntityUid controller)
        {
            Target = target;
            Controller = controller;
            ControllerOpenAttempted = false;
            ControllerUiWasOpenAtAttempt = false;
            InteractionRangeAtAttempt = float.NaN;
            ControllerAccessibilityChecked = false;
            ControllerAccessibilityHandled = false;
            ControllerAccessible = false;
        }

        public RemoteControlUiInteractionActorEvent RaiseRemoteUiInteractionActor(
            EntityUid controller,
            EntityUid target,
            Enum uiKey,
            bool isOpenAttempt)
        {
            var args = new RemoteControlUiInteractionActorEvent(controller, target, uiKey, isOpenAttempt);
            RaiseLocalEvent(ref args);
            return args;
        }

        private void OnBoundInterfaceMessageAttempt(ref BoundUserInterfaceMessageAttempt args)
        {
            if (args.Target != Target
                || args.Actor != Controller
                || args.Message is not OpenBoundInterfaceMessage)
                return;

            var ui = EntityManager.System<SharedUserInterfaceSystem>();
            ControllerOpenAttempted = true;
            ControllerUiWasOpenAtAttempt = ui.IsUiOpen((args.Target, null), args.UiKey, args.Actor);
            InteractionRangeAtAttempt = ui.GetUiRange((args.Target, null), args.UiKey);
        }

        private void OnAccessibleOverride(Entity<BorgSwitchableTypeComponent> entity, ref AccessibleOverrideEvent args)
        {
            if (entity.Owner != Target || args.User != Controller)
                return;

            ControllerAccessibilityChecked = true;
            ControllerAccessibilityHandled = args.Handled;
            ControllerAccessible = args.Accessible;
        }
    }
}
