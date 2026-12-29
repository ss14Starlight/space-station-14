#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Starlight.Ghost;

[TestFixture]
public sealed class GhostRoleNonAliveTest : GameTest
{
    private const string TakeoverMobProtoId = "GhostRoleNonAliveTestTakeoverMob";
    private const string PlainMobProtoId = "GhostRoleNonAliveTestPlainMob";

    [TestPrototypes]
    private const string Prototypes = $"""
        - type: entity
          id: {TakeoverMobProtoId}
          components:
          - type: MindContainer
          - type: GhostRole
          - type: GhostTakeoverAvailable
          - type: MobState

        - type: entity
          id: {PlainMobProtoId}
          components:
          - type: MindContainer
          - type: MobState
        """;

    public override PoolSettings PoolSettings => new() { Dirty = true };

    [Test]
    public async Task RoleAddedToDeadMobIsHiddenUntilRevived()
    {
        var pair = Pair;
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var ghostRoles = entMan.System<GhostRoleSystem>();
        var mobState = entMan.System<MobStateSystem>();
        var mapData = await pair.CreateTestMap();

        var baseline = 0;
        EntityUid mob = default;
        await server.WaitAssertion(() =>
        {
            baseline = ghostRoles.GetGhostRoleCount();
            mob = entMan.SpawnEntity(PlainMobProtoId, mapData.GridCoords);
            mobState.ChangeMobState(mob, MobState.Dead);

            entMan.AddComponent<GhostTakeoverAvailableComponent>(mob);
            entMan.AddComponent<GhostRoleComponent>(mob);
            Assert.That(ghostRoles.GetGhostRoleCount(), Is.EqualTo(baseline));

            mobState.ChangeMobState(mob, MobState.Critical);
            Assert.That(ghostRoles.GetGhostRoleCount(), Is.EqualTo(baseline));

            mobState.ChangeMobState(mob, MobState.Alive);
            Assert.That(ghostRoles.GetGhostRoleCount(), Is.EqualTo(baseline + 1));
        });
    }

    [Test]
    public async Task LeavingDeadBodyDoesNotOfferRoleUntilRevived()
    {
        var pair = Pair;
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var ghostRoles = entMan.System<GhostRoleSystem>();
        var mobState = entMan.System<MobStateSystem>();
        var mindSystem = entMan.System<SharedMindSystem>();
        var mapData = await pair.CreateTestMap();

        var baseline = 0;
        EntityUid mob = default;
        await server.WaitAssertion(() =>
        {
            baseline = ghostRoles.GetGhostRoleCount();
            mob = entMan.SpawnEntity(TakeoverMobProtoId, mapData.GridCoords);
            Assert.That(ghostRoles.GetGhostRoleCount(), Is.EqualTo(baseline + 1));

            var mind = mindSystem.CreateMind(null);
            mindSystem.TransferTo(mind, mob);
            Assert.That(ghostRoles.GetGhostRoleCount(), Is.EqualTo(baseline));

            mobState.ChangeMobState(mob, MobState.Dead);
            mindSystem.TransferTo(mind, null, createGhost: false);
            Assert.Multiple(() =>
            {
                Assert.That(entMan.GetComponent<GhostRoleComponent>(mob).Taken, Is.False);
                Assert.That(ghostRoles.GetGhostRoleCount(), Is.EqualTo(baseline));
            });

            mobState.ChangeMobState(mob, MobState.Alive);
            Assert.That(ghostRoles.GetGhostRoleCount(), Is.EqualTo(baseline + 1));
        });
    }
}
