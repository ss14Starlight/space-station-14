#nullable enable
using System;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._Starlight.Silicons;
using Content.Server.EUI;
using Content.Server.Ghost;
using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Ghost.Roles.Raffles;
using Content.Server.Mind;
using Content.Server.RandomMetadata;
using Content.Server.Silicons.Borgs;
using Content.Shared._Starlight.Silicons.Borgs;
using Content.Shared.Ghost;
using Content.Shared.Ghost.Roles.Raffles;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.NameModifier.EntitySystems;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Robust.Server.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Player;

namespace Content.IntegrationTests.Tests._Starlight.Ghost;

/// <summary>
/// A borg's player lives in the chassis while its ghost role may live on the brain inside.
/// Checks that neither half can be offered to, or taken by, a ghost while a player holds the other.
/// </summary>
[TestFixture]
public sealed class BorgGhostRoleTest : GameTest
{
    private const string XenoborgProtoId = "XenoborgHeavyPrinted"; // Comes with an empty MMI installed.
    private const string BorgProtoId = "BorgChassisGeneric";
    private const string BrainProtoId = "MMI";
    private const string OneTimeBorgProtoId = "TestOneTimeGhostRoleBorg";
    private const string BrainlessBorgProtoId = "TestBrainlessGhostRoleBorg"; // Like a xenoroach.
    private const string OtherNamesBorgProtoId = "TestOtherNamesBorg";

    [TestPrototypes]
    private const string Prototypes = $"""
    -
        type: entity
        parent: PlayerBorgBattery
        id: {OneTimeBorgProtoId}
        components:
            -
                type: GhostRole
                reregister: false
            -
                type: GhostTakeoverAvailable
    -
        type: entity
        parent: BorgChassisGeneric
        id: {BrainlessBorgProtoId}
        components:
            -
                type: GhostRole
            -
                type: GhostTakeoverAvailable
    -
        type: entity
        parent: PlayerBorgBattery
        id: {OtherNamesBorgProtoId}
        components:
            -
                type: RandomMetadata
                nameSegments:
                    - NamesSyndiBorgi
    """;

    public override PoolSettings PoolSettings => new()
    {
        Dirty = true,
        DummyTicker = false,
        Connected = true,
    };

    private IEntityManager _entMan = default!;
    private GhostRoleSystem _ghostRoles = default!;
    private MindSystem _minds = default!;
    private BorgSystem _borgs = default!;
    private ContainerSystem _containers = default!;

    private async Task<(ICommonSession[] Players, EntityUid Chassis, EntityUid Brain)> SetupBorg(string chassisProto = XenoborgProtoId)
    {
        _entMan = Pair.Server.EntMan;
        _ghostRoles = _entMan.System<GhostRoleSystem>();
        _minds = _entMan.System<MindSystem>();
        _borgs = _entMan.System<BorgSystem>();
        _containers = _entMan.System<ContainerSystem>();

        var map = await Pair.CreateTestMap();
        var players = await Pair.Server.AddDummySessions(3);
        await Pair.RunTicksSync(5);

        EntityUid chassis = default;
        EntityUid brain = default;
        await Pair.Server.WaitAssertion(() =>
        {
            chassis = _entMan.SpawnAtPosition(chassisProto, map.GridCoords);
            var slot = _entMan.GetComponent<BorgChassisComponent>(chassis).BrainContainer;
            if (slot.ContainedEntity == null)
                Assert.That(_containers.Insert(_entMan.SpawnAtPosition(BrainProtoId, map.GridCoords), slot));

            Assert.That(slot.ContainedEntity, Is.Not.Null);
            brain = slot.ContainedEntity!.Value;
        });

        return (players, chassis, brain);
    }

    private bool IsOffered(EntityUid uid)
    {
        foreach (var role in _ghostRoles.GhostRoles)
        {
            if (role.Owner == uid)
                return true;
        }

        return false;
    }

    private bool Take(ICommonSession player, EntityUid uid)
        => IsOffered(uid) && _ghostRoles.Takeover(player, _entMan.GetComponent<GhostRoleComponent>(uid).Identifier);

    private Entity<MindComponent> PutPlayerIn(ICommonSession player, EntityUid uid)
    {
        var mind = _minds.CreateMind(player.UserId);
        _minds.TransferTo(mind, uid, mind: mind.Comp);
        return mind;
    }

    private void ReinstallBrain(EntityUid chassis, EntityUid brain)
    {
        var slot = _entMan.GetComponent<BorgChassisComponent>(chassis).BrainContainer;
        Assert.That(_containers.Remove(brain, slot));
        Assert.That(_containers.Insert(brain, slot));
    }

    /// <summary>
    /// One player refuses borging, a second takes the resulting brain role, then the brain is moved between chassis.
    /// </summary>
    private void DenyThenTakeRole(ICommonSession denier, ICommonSession taker, EntityUid chassis, EntityUid brain)
    {
        var mind = PutPlayerIn(denier, brain);
        _borgs.OpenGhostRole(brain, mind.Owner, mind.Comp);
        Assert.That(IsOffered(brain), "Refusing to be borged should offer the brain.");

        Assert.That(Take(taker, brain), "An empty brain in an empty chassis should be takeable.");
        Assert.That(taker.AttachedEntity, Is.EqualTo(chassis));
        Assert.That(IsOffered(brain), Is.False);
    }

    [Test]
    public async Task ReinstalledBrainCannotBeStolen()
    {
        var (players, chassis, brain) = await SetupBorg();

        await Pair.Server.WaitAssertion(() =>
        {
            DenyThenTakeRole(players[0], players[1], chassis, brain);
            ReinstallBrain(chassis, brain);
            Assert.That(players[1].AttachedEntity, Is.EqualTo(chassis));

            var offered = IsOffered(brain);
            var stolen = Take(players[2], brain);

            Assert.That(players[1].AttachedEntity, Is.EqualTo(chassis), "The borg's player was kicked out.");
            Assert.That(stolen, Is.False, "A ghost took the brain of an occupied borg.");
            Assert.That(offered, Is.False, "The brain of an occupied borg was offered as a ghost role.");
        });
    }

    [Test]
    public async Task ChassisIsNotOfferedWhilePlayerIsInRemovedBrain()
    {
        var (players, chassis, brain) = await SetupBorg(BorgProtoId);

        await Pair.Server.WaitAssertion(() =>
        {
            _entMan.AddComponent<GhostTakeoverAvailableComponent>(chassis);
            _entMan.AddComponent<GhostRoleComponent>(chassis);
            Assert.That(Take(players[0], chassis));

            var slot = _entMan.GetComponent<BorgChassisComponent>(chassis).BrainContainer;
            Assert.That(_containers.Remove(brain, slot));
            Assert.That(players[0].AttachedEntity, Is.EqualTo(brain));
            Assert.That(IsOffered(chassis), Is.False, "The chassis was offered while its player sat in the removed brain.");
        });
    }

    [Test]
    public async Task OccupyingChassisClosesBrainRoleAndRaffle()
    {
        var (players, chassis, brain) = await SetupBorg();
        uint identifier = 0;

        await Pair.Server.WaitAssertion(() =>
        {
            _entMan.AddComponent<GhostTakeoverAvailableComponent>(brain);
            var role = _entMan.AddComponent<GhostRoleComponent>(brain);
            role.RaffleConfig = new GhostRoleRaffleConfig(new GhostRoleRaffleSettings
            {
                InitialDuration = 30,
                JoinExtendsDurationBy = 0,
                MaxDuration = 30,
            });
            identifier = role.Identifier;

            _ghostRoles.Request(players[2], identifier);
            Assert.That(_entMan.HasComponent<GhostRoleRaffleComponent>(brain), "The raffle should have started.");

            PutPlayerIn(players[0], chassis);
            Assert.That(IsOffered(brain), Is.False);
            Assert.That(_ghostRoles.Takeover(players[2], identifier), Is.False);
        });

        await Pair.RunTicksSync(5);

        await Pair.Server.WaitAssertion(() =>
        {
            Assert.That(_entMan.HasComponent<GhostRoleRaffleComponent>(brain), Is.False);
            Assert.That(players[0].AttachedEntity, Is.EqualTo(chassis));
        });
    }

    [Test]
    public async Task RoleAddedToOccupiedBorgBrainIsRefused()
    {
        var (players, chassis, brain) = await SetupBorg();

        await Pair.Server.WaitAssertion(() =>
        {
            PutPlayerIn(players[0], chassis);

            _entMan.AddComponent<GhostTakeoverAvailableComponent>(brain);
            _entMan.AddComponent<GhostRoleComponent>(brain);

            Assert.That(IsOffered(brain), Is.False);
            Assert.That(Take(players[2], brain), Is.False);
            Assert.That(players[0].AttachedEntity, Is.EqualTo(chassis));
        });
    }

    /// <summary>
    /// A brain that is already listed is taken off the list when a brainless, occupied chassis receives it.
    /// </summary>
    [Test]
    public async Task ListedBrainInstalledInOccupiedChassisCannotBeTaken()
    {
        var (players, chassis, brain) = await SetupBorg();

        await Pair.Server.WaitAssertion(() =>
        {
            var slot = _entMan.GetComponent<BorgChassisComponent>(chassis).BrainContainer;
            Assert.That(_containers.Remove(brain, slot));

            _entMan.AddComponent<GhostTakeoverAvailableComponent>(brain);
            _entMan.AddComponent<GhostRoleComponent>(brain);
            Assert.That(IsOffered(brain));

            var identifier = _entMan.GetComponent<GhostRoleComponent>(brain).Identifier;
            PutPlayerIn(players[0], chassis);
            Assert.That(_containers.Insert(brain, slot));

            Assert.That(IsOffered(brain), Is.False);
            Assert.That(_ghostRoles.Takeover(players[2], identifier), Is.False);
            Assert.That(players[0].AttachedEntity, Is.EqualTo(chassis));
        });
    }

    /// <summary>
    /// The brain is still offered again when its player really leaves.
    /// </summary>
    [Test]
    public async Task LooseBrainIsOfferedAgainAfterPlayerLeaves()
    {
        var (players, chassis, brain) = await SetupBorg();

        await Pair.Server.WaitAssertion(() =>
        {
            DenyThenTakeRole(players[0], players[1], chassis, brain);

            var slot = _entMan.GetComponent<BorgChassisComponent>(chassis).BrainContainer;
            Assert.That(_containers.Remove(brain, slot));
            Assert.That(players[1].AttachedEntity, Is.EqualTo(brain));
            Assert.That(IsOffered(brain), Is.False);

            Assert.That(_minds.TryGetMind(brain, out var mindId, out var mind));
            _minds.TransferTo(mindId, null, mind: mind);

            Assert.That(IsOffered(brain));
            Assert.That(Take(players[2], brain));
            Assert.That(players[2].AttachedEntity, Is.EqualTo(brain));
        });
    }

    /// <summary>
    /// Does what the /ghost command does.
    /// </summary>
    private void Ghost(ICommonSession player)
    {
        Assert.That(_minds.TryGetMind(player.UserId, out var mindId, out var mind));
        Assert.That(_entMan.System<GhostSystem>().OnGhostAttempt(mindId!.Value, true, true, mind: mind));
        Assert.That(_entMan.HasComponent<GhostComponent>(player.AttachedEntity));
    }

    /// <summary>
    /// Ghosting out of a borg frees it for another player, whether or not its brain was ever reinstalled.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AbandonedBorgIsOfferedAgain(bool reinstallBrain)
    {
        var (players, chassis, brain) = await SetupBorg(BorgProtoId);

        await Pair.Server.WaitAssertion(() =>
        {
            DenyThenTakeRole(players[0], players[1], chassis, brain);
            if (reinstallBrain)
                ReinstallBrain(chassis, brain);

            Assert.That(IsOffered(brain), Is.False);

            Ghost(players[1]);
            Assert.That(IsOffered(brain), "Ghosting out of the borg should reopen its role.");

            Assert.That(Take(players[2], brain));
            Assert.That(players[2].AttachedEntity, Is.EqualTo(chassis));
            Assert.That(IsOffered(brain), Is.False);
        });
    }

    /// <summary>
    /// If both halves have a ghost role, abandoning the borg only reopens the one on the chassis.
    /// </summary>
    [Test]
    public async Task AbandonedBorgIsOfferedOnce()
    {
        var (players, chassis, brain) = await SetupBorg(BorgProtoId);

        await Pair.Server.WaitAssertion(() =>
        {
            DenyThenTakeRole(players[0], players[1], chassis, brain);
            _entMan.AddComponent<GhostTakeoverAvailableComponent>(chassis);
            _entMan.AddComponent<GhostRoleComponent>(chassis);

            Ghost(players[1]);
            Assert.That(IsOffered(chassis));
            Assert.That(IsOffered(brain), Is.False);

            Assert.That(Take(players[2], chassis));
            Assert.That(players[2].AttachedEntity, Is.EqualTo(chassis));
        });
    }

    /// <summary>
    /// Spawns a borg and returns it with the brain that its prototype installed.
    /// </summary>
    private async Task<(ICommonSession[] Players, EntityUid Chassis, EntityUid Brain)> SetupFilledBorg(string proto)
    {
        var (players, _, _) = await SetupBorg(BorgProtoId);
        EntityUid chassis = default;
        EntityUid brain = default;

        await Pair.Server.WaitAssertion(() =>
        {
            chassis = _entMan.SpawnAtPosition(proto, Pair.TestMap!.GridCoords);
            var installed = _entMan.GetComponent<BorgChassisComponent>(chassis).BrainEntity;
            Assert.That(installed, Is.Not.Null, $"{proto} should come with a brain.");
            brain = installed!.Value;
        });

        return (players, chassis, brain);
    }

    /// <summary>
    /// Runs an assertion, then lets deferred component removals happen like they would between player actions.
    /// </summary>
    private async Task Step(Action action)
    {
        await Pair.Server.WaitAssertion(action);
        await Pair.RunTicksSync(3);
    }

    /// <summary>
    /// A positronic brain switched on by hand and then installed can be passed on from player to player.
    /// </summary>
    [Test]
    public async Task AbandonedPositronicBorgIsOfferedAgain()
    {
        var (players, chassis, _) = await SetupBorg(BorgProtoId);
        var slot = _entMan.GetComponent<BorgChassisComponent>(chassis).BrainContainer;
        EntityUid brain = default;

        await Step(() =>
        {
            Assert.That(_containers.Remove(slot.ContainedEntity!.Value, slot));
            brain = _entMan.SpawnAtPosition("PositronicBrain", Pair.TestMap!.GridCoords);
            Assert.That(IsOffered(brain), Is.False);
            _entMan.System<ToggleableGhostRoleSystem>().StartSearching(brain);
            Assert.That(Take(players[0], brain));
        });

        await Step(() =>
        {
            Assert.That(_containers.Insert(brain, slot));
            Assert.That(players[0].AttachedEntity, Is.EqualTo(chassis));
        });

        for (var i = 0; i < 2; i++)
        {
            var (leaver, joiner) = (players[i], players[i + 1]);
            await Step(() =>
            {
                Assert.That(IsOffered(brain), Is.False);
                Ghost(leaver);
                Assert.That(IsOffered(brain));
            });
            await Step(() =>
            {
                Assert.That(Take(joiner, brain));
                Assert.That(joiner.AttachedEntity, Is.EqualTo(chassis));
            });
        }
    }

    private void SetName(EntityUid uid, string name)
        => _entMan.System<MetaDataSystem>().SetEntityName(uid, name);

    private string GetName(EntityUid uid)
        => _entMan.System<NameModifierSystem>().GetBaseName(uid);

    /// <summary>
    /// Every kind of borg brings its own name lists, so ask the borg itself which ones apply.
    /// </summary>
    private void AssertNameFitsBorg(EntityUid chassis)
    {
        var name = GetName(chassis);
        foreach (var segment in _entMan.GetComponent<RandomMetadataComponent>(chassis).NameSegments!)
        {
            var names = Pair.Server.ProtoMan.Index(segment).Values;
            Assert.That(names.Any(id => name.Contains(Loc.GetString(id))), $"{name} should have come from {segment}.");
        }
    }

    /// <summary>
    /// A new player must not go by the name of whoever left the borg. The old name stays until someone new joins.
    /// </summary>
    [TestCase("PlayerBorgBattery")]
    [TestCase("StationBorgiChassis")]
    [TestCase(OtherNamesBorgProtoId)]
    public async Task NewPlayerDoesNotInheritBorgName(string proto)
    {
        var (players, chassis, brain) = await SetupFilledBorg(proto);

        await Step(() =>
        {
            SetName(chassis, "Custom Name");
            SetName(brain, "Custom Name");
            PutPlayerIn(players[0], chassis);
        });
        await Step(() =>
        {
            Ghost(players[0]);
            Assert.That(GetName(chassis), Is.EqualTo("Custom Name"));
        });
        await Step(() =>
        {
            Assert.That(Take(players[1], brain));
            Assert.That(players[1].AttachedEntity, Is.EqualTo(chassis));

            var name = GetName(chassis);
            Assert.That(name, Is.Not.EqualTo("Custom Name"));
            Assert.That(GetName(brain), Is.EqualTo(name));
            Assert.That(_minds.TryGetMind(chassis, out _, out var mind));
            Assert.That(mind!.CharacterName, Does.StartWith(name));

            AssertNameFitsBorg(chassis);
        });
    }

    /// <summary>
    /// The name is kept if its owner comes back, or if someone picked a new one for the empty borg.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task BorgNameIsKeptForOwnerOrIfRenamed(bool ownerReturns)
    {
        var (players, chassis, brain) = await SetupFilledBorg("PlayerBorgBattery");

        await Step(() =>
        {
            SetName(chassis, "Custom Name");
            SetName(brain, "Custom Name");
            PutPlayerIn(players[0], chassis);
        });
        await Step(() => Ghost(players[0]));
        await Step(() =>
        {
            if (!ownerReturns)
            {
                SetName(chassis, "Robotics Name");
                SetName(brain, "Robotics Name");
            }

            Assert.That(Take(players[ownerReturns ? 0 : 1], brain));
            Assert.That(GetName(chassis), Is.EqualTo(ownerReturns ? "Custom Name" : "Robotics Name"));
        });
    }

    /// <summary>
    /// Taking a borg apart, before or after its player ghosts, does not let its name slip through to a new player.
    /// </summary>
    [Test]
    public async Task NewPlayerDoesNotInheritNameThroughParts([Values] bool newBrain, [Values] bool ghostFirst)
    {
        var (players, chassis, brain) = await SetupFilledBorg(OtherNamesBorgProtoId);
        var slot = _entMan.GetComponent<BorgChassisComponent>(chassis).BrainContainer;

        await Step(() =>
        {
            SetName(chassis, "Custom Name");
            SetName(brain, "Custom Name");
            PutPlayerIn(players[0], chassis);
        });
        await Step(() =>
        {
            if (ghostFirst)
                Ghost(players[0]);

            Assert.That(_containers.Remove(brain, slot));
        });
        await Step(() =>
        {
            if (!ghostFirst)
                Ghost(players[0]);
        });
        await Step(() =>
        {
            if (newBrain)
                brain = _entMan.SpawnAtPosition("PositronicBrain", Pair.TestMap!.GridCoords);

            if (!IsOffered(brain))
                _entMan.System<ToggleableGhostRoleSystem>().StartSearching(brain);

            Assert.That(Take(players[1], brain));
            Assert.That(GetName(brain), Is.EqualTo(_entMan.GetComponent<MetaDataComponent>(brain).EntityPrototype!.Name));
        });
        await Step(() =>
        {
            Assert.That(_containers.Insert(brain, slot));
            Assert.That(players[1].AttachedEntity, Is.EqualTo(chassis));
            Assert.That(GetName(chassis), Is.Not.EqualTo("Custom Name"));
            Assert.That(GetName(brain), Is.EqualTo(GetName(chassis)));
            AssertNameFitsBorg(chassis);
        });
    }

    /// <summary>
    /// Refusing to be borged is not playing the borg, so the name that robotics gave it stays. That includes a player
    /// who only got into the chassis because the brain was reinstalled before they answered.
    /// </summary>
    [Test]
    public async Task RefusingBorgingKeepsBorgName([Values] bool reinstallBrain)
    {
        var (players, chassis, brain) = await SetupBorg(BorgProtoId);

        await Step(() =>
        {
            SetName(chassis, "Robotics Name");
            SetName(brain, "Robotics Name");

            var mind = PutPlayerIn(players[0], brain);
            var eui = OpenConsentWindow(players[0], brain, mind);

            if (reinstallBrain)
                ReinstallBrain(chassis, brain);

            Assert.That(players[0].AttachedEntity, Is.EqualTo(reinstallBrain ? chassis : brain));

            eui.HandleMessage(new AcceptBorgingChoiceMessage(AcceptBorgingUiButton.Deny));
            Assert.That(Take(players[1], brain));
            Assert.That(players[1].AttachedEntity, Is.EqualTo(chassis));
            Assert.That(GetName(chassis), Is.EqualTo("Robotics Name"));
        });
    }

    /// <summary>
    /// Accepting makes it the player's borg, even if they were already in the chassis by then.
    /// </summary>
    [Test]
    public async Task AcceptingBorgingInChassisClaimsBorgName()
    {
        var (players, chassis, brain) = await SetupFilledBorg("PlayerBorgBattery");

        await Step(() =>
        {
            SetName(chassis, "Custom Name");
            SetName(brain, "Custom Name");

            var mind = PutPlayerIn(players[0], chassis);
            var eui = OpenConsentWindow(players[0], brain, mind);
            eui.HandleMessage(new AcceptBorgingChoiceMessage(AcceptBorgingUiButton.Accept));
            Assert.That(players[0].AttachedEntity, Is.EqualTo(chassis));
        });
        await Step(() => Ghost(players[0]));
        await Step(() =>
        {
            Assert.That(Take(players[1], brain));
            Assert.That(GetName(chassis), Is.Not.EqualTo("Custom Name"));
        });
    }

    [Test]
    public async Task AbandonedPrebuiltBorgIsOffered()
    {
        var (players, chassis, brain) = await SetupFilledBorg("PlayerBorgBattery");

        await Step(() =>
        {
            Assert.That(IsOffered(brain), Is.False);
            PutPlayerIn(players[0], chassis);
        });
        await Step(() =>
        {
            Ghost(players[0]);
            Assert.That(IsOffered(brain));
        });
        await Step(() =>
        {
            Assert.That(Take(players[1], brain));
            Assert.That(players[1].AttachedEntity, Is.EqualTo(chassis));
        });
    }

    /// <summary>
    /// Station borgis can be joined as soon as they exist, and again once their player leaves.
    /// </summary>
    [TestCase("StationBorgiChassis")]
    [TestCase("SmartSubwooferBorgiChassis")]
    [TestCase("SubwooferBorgiChassis")]
    public async Task NewBorgiIsOffered(string proto)
    {
        var (players, chassis, brain) = await SetupFilledBorg(proto);

        await Step(() =>
        {
            Assert.That(IsOffered(brain));
            Assert.That(Take(players[0], brain));
            Assert.That(players[0].AttachedEntity, Is.EqualTo(chassis));
        });
        await Step(() =>
        {
            Assert.That(IsOffered(brain), Is.False);
            Ghost(players[0]);
            Assert.That(IsOffered(brain));
        });
    }

    /// <summary>
    /// A broken borg is only offered once it has been repaired, or once its brain has been taken out.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task BrokenBorgIsNotOffered(bool repair)
    {
        var (players, chassis, brain) = await SetupFilledBorg("PlayerBorgBattery");
        var mobState = _entMan.System<MobStateSystem>();

        await Step(() =>
        {
            var mind = PutPlayerIn(players[0], chassis);
            mobState.ChangeMobState(chassis, MobState.Dead);
            _minds.TransferTo(mind.Owner, null, mind: mind.Comp);
            Assert.That(IsOffered(brain), Is.False);
        });
        await Step(() =>
        {
            if (repair)
                mobState.ChangeMobState(chassis, MobState.Alive);
            else
                Assert.That(_containers.Remove(brain, _entMan.GetComponent<BorgChassisComponent>(chassis).BrainContainer));

            Assert.That(IsOffered(brain));
        });
    }

    /// <summary>
    /// Breaking a borg that nobody plays takes its role and raffle off the list until it is repaired.
    /// </summary>
    [TestCase(MobState.Critical)]
    [TestCase(MobState.Dead)]
    public async Task BreakingOfferedBorgClosesRole(MobState state)
    {
        var (players, chassis, brain) = await SetupFilledBorg("StationBorgiChassis");
        var mobState = _entMan.System<MobStateSystem>();
        uint identifier = 0;

        await Step(() =>
        {
            var role = _entMan.GetComponent<GhostRoleComponent>(brain);
            role.RaffleConfig = new GhostRoleRaffleConfig(new GhostRoleRaffleSettings
            {
                InitialDuration = 30,
                JoinExtendsDurationBy = 0,
                MaxDuration = 30,
            });
            identifier = role.Identifier;
            _ghostRoles.Request(players[0], identifier);
            Assert.That(_entMan.HasComponent<GhostRoleRaffleComponent>(brain), "The raffle should have started.");

            mobState.ChangeMobState(chassis, state);
            Assert.That(IsOffered(brain), Is.False, "A broken borg was offered as a ghost role.");
            Assert.That(_ghostRoles.Takeover(players[0], identifier), Is.False);
        });
        await Step(() =>
        {
            Assert.That(_entMan.HasComponent<GhostRoleRaffleComponent>(brain), Is.False);

            mobState.ChangeMobState(chassis, MobState.Alive);
            Assert.That(IsOffered(brain), "Repairing the borg should offer it again.");
            Assert.That(Take(players[0], brain));
            Assert.That(players[0].AttachedEntity, Is.EqualTo(chassis));
        });
    }

    /// <summary>
    /// Installing a switched on brain in a broken borg takes it off the list, and taking it out puts it back.
    /// </summary>
    [Test]
    public async Task BrainInstalledInBrokenBorgIsNotOffered()
    {
        var (_, chassis, brain) = await SetupFilledBorg("StationBorgiChassis");
        var slot = _entMan.GetComponent<BorgChassisComponent>(chassis).BrainContainer;

        await Step(() =>
        {
            Assert.That(_containers.Remove(brain, slot));
            _entMan.System<MobStateSystem>().ChangeMobState(chassis, MobState.Dead);
            Assert.That(IsOffered(brain));

            Assert.That(_containers.Insert(brain, slot));
            Assert.That(IsOffered(brain), Is.False);

            Assert.That(_containers.Remove(brain, slot));
            Assert.That(IsOffered(brain));
        });
    }

    /// <summary>
    /// Breaking and repairing a borg whose brain was never switched on doesn't switch it on.
    /// </summary>
    [Test]
    public async Task RepairingBorgKeepsBrainOff()
    {
        var (_, chassis, brain) = await SetupFilledBorg("PlayerBorgBattery");
        var mobState = _entMan.System<MobStateSystem>();

        await Step(() =>
        {
            mobState.ChangeMobState(chassis, MobState.Dead);
            mobState.ChangeMobState(chassis, MobState.Alive);
            Assert.That(IsOffered(brain), Is.False);
        });
    }

    /// <summary>
    /// A station AI that shunts into a borg only borrows it, so the borg's role is back once the AI returns to its core.
    /// </summary>
    [Test]
    public async Task StationAiShuntOnlyBorrowsBorg()
    {
        var (players, chassis, brain) = await SetupBorg(BorgProtoId);
        EntityUid ai = default;

        await Step(() =>
        {
            var slot = _entMan.GetComponent<BorgChassisComponent>(chassis).BrainContainer;
            Assert.That(_containers.Remove(brain, slot));
            brain = _entMan.SpawnAtPosition("AiInterfaceCube", Pair.TestMap!.GridCoords);
            Assert.That(_containers.Insert(brain, slot));

            _entMan.AddComponent<GhostTakeoverAvailableComponent>(chassis);
            _entMan.AddComponent<GhostRoleComponent>(chassis);
            Assert.That(IsOffered(chassis));

            var core = _entMan.SpawnAtPosition("PlayerStationAi", Pair.TestMap!.GridCoords);
            ai = _entMan.SpawnAtPosition("StationAiBrainConstructed", Pair.TestMap!.GridCoords);
            Assert.That(_containers.TryGetContainer(core, StationAiCoreComponent.Container, out var coreContainer));
            Assert.That(_containers.Insert(ai, coreContainer!));
            PutPlayerIn(players[0], ai);
        });
        await Step(() =>
        {
            _entMan.EventBus.RaiseLocalEvent(ai, new AIShuntActionEvent { Target = chassis, Performer = ai, IgnoreCameraView = true });
            Assert.That(players[0].AttachedEntity, Is.EqualTo(chassis));
            Assert.That(IsOffered(chassis), Is.False);
        });
        await Step(() =>
        {
            _entMan.EventBus.RaiseLocalEvent(chassis, new AIUnShuntActionEvent { Performer = chassis });
            Assert.That(players[0].AttachedEntity, Is.EqualTo(ai));
            Assert.That(IsOffered(chassis), "The AI only borrowed the borg.");
            Assert.That(IsOffered(brain), Is.False);
        });
    }

    /// <summary>
    /// A player who moves to an unrelated borg has left the first one, even though both are borgs.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task MovingToAnotherBorgOffersFirstBorg(bool chassisRole)
    {
        var (players, chassis, brain) = await SetupFilledBorg("StationBorgiChassis");
        var offered = chassisRole ? chassis : brain;

        await Step(() =>
        {
            if (chassisRole)
            {
                _entMan.AddComponent<GhostTakeoverAvailableComponent>(chassis);
                _entMan.AddComponent<GhostRoleComponent>(chassis);
            }

            Assert.That(Take(players[0], offered));
            Assert.That(players[0].AttachedEntity, Is.EqualTo(chassis));
        });
        await Step(() =>
        {
            var other = _entMan.SpawnAtPosition("PlayerBorgBattery", Pair.TestMap!.GridCoords);
            Assert.That(_minds.TryGetMind(chassis, out var mindId, out var mind));
            _minds.TransferTo(mindId, other, mind: mind);

            Assert.That(players[0].AttachedEntity, Is.EqualTo(other));
            Assert.That(IsOffered(offered), "The first borg was left for good.");
        });
    }

    /// <summary>
    /// A loose brain that never came out of the body is unrelated to it, even if the body has no brain of its own.
    /// </summary>
    [TestCase(BrainlessBorgProtoId, "PositronicBrain")]
    [TestCase("MMI", "OrganHumanBrain")]
    public async Task MovingToUnrelatedBrainOffersBody(string bodyProto, string brainProto)
    {
        var (players, _, _) = await SetupBorg(BorgProtoId);
        EntityUid body = default;

        await Step(() =>
        {
            body = _entMan.SpawnAtPosition(bodyProto, Pair.TestMap!.GridCoords);
            if (!IsOffered(body))
            {
                _entMan.AddComponent<GhostTakeoverAvailableComponent>(body);
                _entMan.AddComponent<GhostRoleComponent>(body);
            }

            Assert.That(Take(players[0], body));
            Assert.That(players[0].AttachedEntity, Is.EqualTo(body));
        });
        await Step(() =>
        {
            var loose = _entMan.SpawnAtPosition(brainProto, Pair.TestMap!.GridCoords);
            Assert.That(_minds.TryGetMind(body, out var mindId, out var mind));
            _minds.TransferTo(mindId, loose, mind: mind);

            Assert.That(players[0].AttachedEntity, Is.EqualTo(loose));
            Assert.That(IsOffered(body), "The player left for an unrelated brain.");
        });
    }

    /// <summary>
    /// Taking the organic brain out of an MMI takes its player along, so the empty MMI must not be offered.
    /// </summary>
    [Test]
    public async Task EmptiedMmiIsNotOffered()
    {
        var (players, _, _) = await SetupBorg(BorgProtoId);

        await Step(() =>
        {
            var mmi = _entMan.SpawnAtPosition(BrainProtoId, Pair.TestMap!.GridCoords);
            var organ = _entMan.SpawnAtPosition("OrganHumanBrain", Pair.TestMap!.GridCoords);
            var slot = _entMan.GetComponent<MMIComponent>(mmi).BrainSlot.ContainerSlot!;
            Assert.That(_containers.Insert(organ, slot));

            var mind = PutPlayerIn(players[0], mmi);
            _borgs.OpenGhostRole(mmi, mind.Owner, mind.Comp);
            Assert.That(Take(players[1], mmi));

            Assert.That(_containers.Remove(organ, slot));
            Assert.That(players[1].AttachedEntity, Is.EqualTo(organ));
            Assert.That(IsOffered(mmi), Is.False);

            Assert.That(_containers.Insert(organ, slot));
            Assert.That(players[1].AttachedEntity, Is.EqualTo(mmi));
            Assert.That(IsOffered(mmi), Is.False);
        });
    }

    /// <summary>
    /// An MMI that lost its player along with the old brain is offered again once it gets a brain without a player.
    /// </summary>
    [Test]
    public async Task RefilledMmiIsOfferedAgain()
    {
        var (players, _, _) = await SetupBorg(BorgProtoId);

        await Step(() =>
        {
            var mmi = _entMan.SpawnAtPosition(BrainProtoId, Pair.TestMap!.GridCoords);
            var oldOrgan = _entMan.SpawnAtPosition("OrganHumanBrain", Pair.TestMap!.GridCoords);
            var newOrgan = _entMan.SpawnAtPosition("OrganHumanBrain", Pair.TestMap!.GridCoords);
            var slot = _entMan.GetComponent<MMIComponent>(mmi).BrainSlot.ContainerSlot!;
            Assert.That(_containers.Insert(oldOrgan, slot));

            var mind = PutPlayerIn(players[0], mmi);
            _borgs.OpenGhostRole(mmi, mind.Owner, mind.Comp);
            Assert.That(Take(players[1], mmi));

            Assert.That(_containers.Remove(oldOrgan, slot));
            Assert.That(IsOffered(mmi), Is.False);

            Assert.That(_containers.Insert(newOrgan, slot));
            Assert.That(IsOffered(mmi), "The new brain has no player.");
            Assert.That(Take(players[0], mmi));
            Assert.That(players[0].AttachedEntity, Is.EqualTo(mmi));
            Assert.That(players[1].AttachedEntity, Is.EqualTo(oldOrgan));
        });
    }

    /// <summary>
    /// Borgs whose own ghost role is meant to be taken only once, such as derelicts, stay that way.
    /// </summary>
    [Test]
    public async Task OneTimeBorgIsNotOfferedAgain()
    {
        var (players, chassis, brain) = await SetupFilledBorg(OneTimeBorgProtoId);

        await Step(() => Assert.That(Take(players[0], chassis)));
        await Step(() =>
        {
            Ghost(players[0]);
            Assert.That(IsOffered(chassis), Is.False);
            Assert.That(IsOffered(brain), Is.False);
        });
    }

    private AcceptBorgingEui OpenConsentWindow(ICommonSession player, EntityUid brain, Entity<MindComponent> mind)
    {
        var eui = new AcceptBorgingEui(brain, mind.Owner, mind.Comp, _borgs);
        Pair.Server.ResolveDependency<EuiManager>().OpenEui(eui, player);
        return eui;
    }

    /// <summary>
    /// A player who left the brain with the consent window still open can no longer affect the borg's new player,
    /// nor be pulled out of wherever they are now.
    /// </summary>
    [Test]
    public async Task StaleConsentAnswerIsIgnored(
        [Values] AcceptBorgingUiButton button,
        [Values] bool movedToNewBody)
    {
        var (players, chassis, brain) = await SetupBorg();

        await Pair.Server.WaitAssertion(() =>
        {
            var mind = PutPlayerIn(players[0], brain);
            var eui = OpenConsentWindow(players[0], brain, mind);

            if (movedToNewBody)
                _minds.TransferTo(mind.Owner, _entMan.SpawnAtPosition("MobHuman", _entMan.GetComponent<TransformComponent>(chassis).Coordinates), mind: mind.Comp);
            else
                Assert.That(_entMan.System<GhostSystem>().OnGhostAttempt(mind.Owner, false));

            var current = players[0].AttachedEntity;
            Assert.That(current, Is.Not.EqualTo(brain));

            PutPlayerIn(players[1], brain);
            Assert.That(players[1].AttachedEntity, Is.EqualTo(chassis));

            eui.HandleMessage(new AcceptBorgingChoiceMessage(button));

            Assert.That(players[1].AttachedEntity, Is.EqualTo(chassis), "The borg's player was kicked out.");
            Assert.That(players[0].AttachedEntity, Is.EqualTo(current), "The former player was moved.");
            Assert.That(IsOffered(brain), Is.False);
            Assert.That(eui.IsShutDown, "The stale window should close.");
        });
    }

    /// <summary>
    /// A brain in a borg's hand is also inside the borg, but a player who joins it must not replace the borg's own.
    /// </summary>
    [TestCase("PositronicBrainSearching")]
    [TestCase("MMI")]
    public async Task JoiningHeldBrainKeepsHolder(string heldProto)
    {
        var (players, chassis, brain) = await SetupFilledBorg("StationBorgiChassis");
        EntityUid held = default;

        await Step(() =>
        {
            Assert.That(Take(players[0], brain));
            held = _entMan.SpawnAtPosition(heldProto, Pair.TestMap!.GridCoords);
            Assert.That(_entMan.System<SharedHandsSystem>().TryPickupAnyHand(chassis, held, checkActionBlocker: false));
            Assert.That(_containers.TryGetContainingContainer(held, out var container));
            Assert.That(container!.Owner, Is.EqualTo(chassis));
        });
        await Step(() =>
        {
            if (IsOffered(held))
                Assert.That(Take(players[1], held));
            else
            {
                // An MMI has no role yet, its player is asked for consent instead.
                var mind = PutPlayerIn(players[1], held);
                var eui = OpenConsentWindow(players[1], held, mind);
                eui.HandleMessage(new AcceptBorgingChoiceMessage(AcceptBorgingUiButton.Accept));
            }

            Assert.That(players[0].AttachedEntity, Is.EqualTo(chassis), "The borg holding the brain lost its player.");
            Assert.That(players[1].AttachedEntity, Is.EqualTo(held));
        });
    }

    [Test]
    public async Task AcceptingBorgingEntersChassis()
    {
        var (players, chassis, brain) = await SetupBorg();

        await Pair.Server.WaitAssertion(() =>
        {
            var mind = PutPlayerIn(players[0], brain);
            var eui = OpenConsentWindow(players[0], brain, mind);

            eui.HandleMessage(new AcceptBorgingChoiceMessage(AcceptBorgingUiButton.Accept));
            Assert.That(players[0].AttachedEntity, Is.EqualTo(chassis));
        });
    }

    /// <summary>
    /// An admin may have put someone else in the chassis while the player in the brain was still deciding.
    /// </summary>
    [Test]
    public async Task AcceptingBorgingKeepsChassisPlayer()
    {
        var (players, chassis, brain) = await SetupBorg();

        await Pair.Server.WaitAssertion(() =>
        {
            var mind = PutPlayerIn(players[0], brain);
            var eui = OpenConsentWindow(players[0], brain, mind);

            PutPlayerIn(players[1], chassis);
            Assert.That(players[1].AttachedEntity, Is.EqualTo(chassis));

            eui.HandleMessage(new AcceptBorgingChoiceMessage(AcceptBorgingUiButton.Accept));
            Assert.That(players[1].AttachedEntity, Is.EqualTo(chassis), "The borg's player was kicked out.");
            Assert.That(players[0].AttachedEntity, Is.EqualTo(brain));
            Assert.That(eui.IsShutDown);
        });
    }

    /// <summary>
    /// Refusing works from the brain, and from the chassis if the brain was reinstalled before the player answered.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task RefusingBorgingOffersBrain(bool reinstallBrain)
    {
        var (players, chassis, brain) = await SetupBorg(BorgProtoId);

        await Pair.Server.WaitAssertion(() =>
        {
            var mind = PutPlayerIn(players[0], brain);
            var eui = OpenConsentWindow(players[0], brain, mind);

            if (reinstallBrain)
                ReinstallBrain(chassis, brain);

            Assert.That(players[0].AttachedEntity, Is.EqualTo(reinstallBrain ? chassis : brain));

            eui.HandleMessage(new AcceptBorgingChoiceMessage(AcceptBorgingUiButton.Deny));
            Assert.That(_entMan.HasComponent<GhostComponent>(players[0].AttachedEntity));
            Assert.That(IsOffered(brain));
        });
    }
}
