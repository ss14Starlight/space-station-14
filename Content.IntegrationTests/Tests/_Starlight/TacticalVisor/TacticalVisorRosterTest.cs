#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.Server._Starlight.TacticalVisor;
using Content.Server.Power.Components;
using Content.Shared._Starlight.TacticalVisor;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._Starlight.TacticalVisor;

public sealed class TacticalVisorRosterTest : GameTest
{
    private const string Blue = "ClothingEyesTacticalVisorV2";
    private const string Red = "ClothingEyesTacticalVisor";
    private EntityUid _console;
    private EntityUid _user;

    private void SetUpConsole(EntityCoordinates at)
    {
        _console = SEntMan.SpawnAtPosition("ComputerTacticalVisorAdministration", at);
        SComp<ApcPowerReceiverComponent>(_console).Powered = true;
        _user = SEntMan.SpawnAtPosition("MobHuman", at);
    }

    private EntityUid Register(string prototype, int squad)
    {
        var at = SComp<TransformComponent>(_user).Coordinates;
        var visor = SEntMan.SpawnAtPosition(prototype, at);
        SEntMan.EventBus.RaiseLocalEvent(_console, new InteractUsingEvent(_user, visor, _console, at));
        var registration = SComp<TacticalVisorRegistrationComponent>(visor);
        SEntMan.EventBus.RaiseLocalEvent(_console, new TacticalVisorMoveMessage(SEntMan.GetNetEntity(visor), registration.Snapshot, squad)
        {
            Actor = _user,
            UiKey = TacticalVisorUiKey.Administration,
        });
        return visor;
    }

    [TestCase(Blue, 13)]
    [TestCase(Red, 8)]
    public async Task TacticalVisorLimitsMatchForConsoleAndFieldPairing(string prototype, int limit)
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            SetUpConsole(map.GridCoords);
            var first = Register(prototype, TacticalVisorMoveMessage.NewSquad);
            var squad = SComp<TacticalVisorRegistrationComponent>(first).Squad;
            Assert.That(squad, Is.Positive);
            var inventory = Server.System<InventorySystem>();
            var leader = SEntMan.SpawnAtPosition(prototype, map.GridCoords);
            Assert.That(inventory.TryEquip(_user, leader, "eyes"), Is.True);
            var tool = SEntMan.SpawnAtPosition("Multitool", map.GridCoords);
            for (var i = 1; i <= limit; i++)
            {
                var registered = Register(prototype, squad);
                var wearer = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
                var field = SEntMan.SpawnAtPosition(prototype, map.GridCoords);
                Assert.That(inventory.TryEquip(wearer, field, "eyes"), Is.True);
                SEntMan.EventBus.RaiseLocalEvent(wearer, new InteractUsingEvent(_user, tool, wearer, map.GridCoords));
                Assert.That(SEntMan.HasComponent<TacticalVisorLinkComponent>(registered), Is.EqualTo(i < limit));
                Assert.That(SEntMan.HasComponent<TacticalVisorLinkComponent>(field), Is.EqualTo(i < limit));
            }

            Assert.That(SComp<TacticalVisorComponent>(leader).SquadSize, Is.EqualTo(limit));
            Assert.That(SComp<TacticalVisorComponent>(first).SquadSize, Is.EqualTo(limit));
            Server.System<SharedMapSystem>().DeleteMap(map.MapId);
        });
    }

    [Test]
    public async Task StaleConsoleEntryCannotJoinTwoIndependentSquads()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            SetUpConsole(map.GridCoords);
            var first = Register(Blue, 1);
            SetUpConsole(map.GridCoords);
            // Simulate a saved roster that still lists a visor managed by a different console.
            SComp<TacticalVisorConsoleComponent>(_console).Visors.Add(first);
            var second = Register(Blue, 1);

            Assert.That(SComp<TacticalVisorComponent>(first).SquadSize, Is.EqualTo(1));
            Assert.That(SComp<TacticalVisorComponent>(second).SquadSize, Is.EqualTo(1));
            Server.System<SharedMapSystem>().DeleteMap(map.MapId);
        });
    }

    [Test]
    public async Task TacticalVisorCommandAppointmentsAreUniqueWithinEachPlatoon()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            SetUpConsole(map.GridCoords);
            TacticalVisorRegistrationComponent Appoint(EntityUid visor, TacticalVisorOfficer officer)
            {
                var registration = SComp<TacticalVisorRegistrationComponent>(visor);
                SEntMan.EventBus.RaiseLocalEvent(_console, new TacticalVisorOfficerMessage(SEntMan.GetNetEntity(visor),
                    registration.Snapshot, officer) { Actor = _user, UiKey = TacticalVisorUiKey.Administration });
                return registration;
            }

            var commander = Appoint(Register(Blue, 1), TacticalVisorOfficer.PlatoonCommander);
            var sergeant = Appoint(Register(Blue, 1), TacticalVisorOfficer.PlatoonSergeant);
            var medic = Appoint(Register(Blue, 1), TacticalVisorOfficer.PlatoonMedic);
            var second = Appoint(Register(Blue, 2), TacticalVisorOfficer.PlatoonMedic);
            Assert.That(commander.Unit.Designation(TacticalVisorFireteam.None, commander.Officer), Is.EqualTo("1-6 PltCO"));
            Assert.That(sergeant.Unit.Designation(TacticalVisorFireteam.A, sergeant.Officer), Is.EqualTo("1-7 PltSgt"));
            Assert.That(medic.Unit.Designation(TacticalVisorFireteam.B, medic.Officer), Is.EqualTo("1-7M PltMed"));

            var replacement = Appoint(Register(Blue, TacticalVisorMoveMessage.NewSquad), TacticalVisorOfficer.PlatoonMedic);
            Assert.That(medic.Officer, Is.EqualTo(TacticalVisorOfficer.None));
            Assert.That(medic.Unit.Designation(TacticalVisorFireteam.B, medic.Officer), Is.EqualTo("1-1B"));
            Assert.That(replacement.Officer, Is.EqualTo(TacticalVisorOfficer.PlatoonMedic));
            Assert.That(second.Unit.Designation(TacticalVisorFireteam.A, second.Officer), Is.EqualTo("2-7M PltMed"));
            foreach (var number in new[] { 3, 4, 5, 8 })
            {
                var visor = Register(Blue, TacticalVisorMoveMessage.NewSquad);
                Assert.That(SComp<TacticalVisorRegistrationComponent>(visor).Unit.Number, Is.EqualTo(number));
            }

            Server.System<SharedMapSystem>().DeleteMap(map.MapId);
        });
    }
}
