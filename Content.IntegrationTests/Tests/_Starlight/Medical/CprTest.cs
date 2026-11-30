#nullable enable
using System.Numerics;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server._Starlight.Medical.Body.Systems;
using Content.Server.Body.Components;
using Content.Shared._Starlight.Medical.Cpr;
using Content.Shared.Alert;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Interaction;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Starlight.Medical;

[TestFixture]
public sealed class CprTest : InteractionTest
{
    private static readonly ProtoId<AlertPrototype> _cprAlert = "Cpr";
    private static readonly ProtoId<DamageTypePrototype> _asphyxiationDamageType = "Asphyxiation";
    private static readonly ProtoId<DamageTypePrototype> _bluntDamageType = "Blunt";

    [TestPrototypes] private const string CprTestPrototypes = """
        - type: entity
          parent: MobHuman
          id: CprTestHuman
          components:
          - type: MobState
            allowedStates:
            - Alive
            - SoftCritical
            - Critical
            - Dead
          - type: MobThresholds
            stateAlertDict:
              Alive: HumanHealth
              SoftCritical: HumanCrit
              Critical: HumanCrit
              Dead: HumanDead

        - type: entity
          id: CprNoLungsTestMob
          components:
          - type: MobState
            allowedStates:
            - Alive
            - SoftCritical
            - Critical
            - Dead
        """;

    [Test]
    public async Task CprRequiresCriticalStateAndLungs()
    {
        var target = await SpawnTarget("CprTestHuman");
        await Server.WaitAssertion(() =>
            Assert.That(
                SEntMan.System<CprSystem>().CanPerformCpr(SPlayer, ToServer(target)),
                Is.False));

        await SetCriticalDamage(target);
        await ChangeState(target, MobState.Critical);
        await RunTicks(5);

        await Server.WaitAssertion(() =>
            Assert.That(
                SEntMan.System<CprSystem>().CanPerformCpr(SPlayer, ToServer(target)),
                Is.True));

        foreach (var state in new[] { MobState.Alive, MobState.SoftCritical, MobState.Dead })
        {
            await ChangeState(target, state);
            await RunTicks(5);
            await Server.WaitAssertion(() =>
                Assert.That(
                    SEntMan.System<CprSystem>().CanPerformCpr(SPlayer, ToServer(target)),
                    Is.False));
        }

        var noLungs = await Spawn("CprNoLungsTestMob");
        await ChangeState(noLungs, MobState.Critical);
        await RunTicks(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(
                SEntMan.System<CprSystem>().CanPerformCpr(SPlayer, ToServer(noLungs)),
                Is.False);
        });
    }

    [Test]
    public async Task CprClickStartsSessionAndAlertStopsIt()
    {
        await AddAtmosphere();
        var target = await SpawnTarget("CprTestHuman");
        await SetCriticalDamage(target);
        await ChangeState(target, MobState.Critical);
        await RunTicks(5);

        await StartCpr(target);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<CprSessionComponent>(SPlayer), Is.True);
            Assert.That(SEntMan.HasComponent<CprTargetComponent>(ToServer(target)), Is.True);
            Assert.That(SEntMan.System<AlertsSystem>().IsShowingAlert(SPlayer, "Cpr"), Is.True);
            Assert.That(
                SEntMan.GetComponent<CprTargetComponent>(ToServer(target)).CompressionLevel,
                Is.EqualTo(CprTargetComponent.InitialCompressionLevel));
        });

        await Server.WaitAssertion(() =>
        {
            var alerts = SEntMan.System<AlertsSystem>();
            Assert.That(
                alerts.ActivateAlert(SPlayer, ProtoMan.Index(_cprAlert)),
                Is.True);
        });

        await RunTicks(3);
        await AssertCprStopped();
        await Server.WaitAssertion(() =>
            Assert.That(SEntMan.HasComponent<CprTargetComponent>(ToServer(target)), Is.False));
    }

    [Test]
    public async Task CprCompressionRateControlsBreathingAndOverpressure()
    {
        await AddAtmosphere();
        var target = await SpawnTarget("CprTestHuman");
        await SetCriticalDamage(target);
        await ChangeState(target, MobState.Critical);
        await RunTicks(5);

        await StartCpr(target);
        await RunSeconds(1f);
        await ClickCpr(target);

        await Server.WaitAssertion(() =>
        {
            var uid = ToServer(target);
            var respirator = SEntMan.GetComponent<RespiratorComponent>(uid);
            var damage = SEntMan.System<DamageableSystem>().GetAllDamage(uid).DamageDict;
            damage.TryGetValue(_bluntDamageType, out var bluntDamage);
            var compressionLevel = SEntMan.GetComponent<CprTargetComponent>(uid).CompressionLevel;

            Assert.That(compressionLevel, Is.GreaterThanOrEqualTo(CprTargetComponent.CenterSegmentStart));
            Assert.That(compressionLevel, Is.LessThan(CprTargetComponent.OverpressureSegmentStart));
            Assert.That(respirator.Status, Is.EqualTo(RespiratorStatus.Inhaling));
            Assert.That(bluntDamage, Is.EqualTo(FixedPoint2.Zero));
        });

        await Server.WaitAssertion(() =>
        {
            var cprTarget = SEntMan.GetComponent<CprTargetComponent>(ToServer(target));
            cprTarget.CompressionLevel = CprTargetComponent.OverpressureSegmentStart - 0.1f;
            var now = Pair.Server.ResolveDependency<IGameTiming>().CurTime;
            cprTarget.LastCompressionTime = now;
        });

        await ClickCpr(target);

        await Server.WaitAssertion(() =>
        {
            var uid = ToServer(target);
            var damage = SEntMan.System<DamageableSystem>().GetAllDamage(uid).DamageDict;
            damage.TryGetValue(_bluntDamageType, out var bluntDamage);
            var compressionLevel = SEntMan.GetComponent<CprTargetComponent>(uid).CompressionLevel;

            Assert.That(compressionLevel, Is.GreaterThanOrEqualTo(CprTargetComponent.OverpressureSegmentStart));
            Assert.That(bluntDamage, Is.EqualTo(FixedPoint2.Zero));
        });

        await Server.WaitAssertion(() =>
        {
            var cprTarget = SEntMan.GetComponent<CprTargetComponent>(ToServer(target));
            cprTarget.CompressionLevel = CprTargetComponent.MaxCompressionLevel;
            var now = Pair.Server.ResolveDependency<IGameTiming>().CurTime;
            cprTarget.LastCompressionTime = now;
        });

        await ClickCpr(target);

        await Server.WaitAssertion(() =>
        {
            var uid = ToServer(target);
            var damage = SEntMan.System<DamageableSystem>().GetAllDamage(uid).DamageDict;
            damage.TryGetValue(_bluntDamageType, out var bluntDamage);
            Assert.That(bluntDamage, Is.EqualTo(FixedPoint2.New(0.5)));
        });

        await Server.WaitAssertion(() =>
        {
            var cprTarget = SEntMan.GetComponent<CprTargetComponent>(ToServer(target));
            cprTarget.CompressionLevel = CprTargetComponent.OverpressureSegmentStart + 0.5f;
            var now = Pair.Server.ResolveDependency<IGameTiming>().CurTime;
            cprTarget.LastCompressionTime = now - TimeSpan.FromSeconds(1);
        });

        await ClickCpr(target);

        await Server.WaitAssertion(() =>
        {
            var uid = ToServer(target);
            var damage = SEntMan.System<DamageableSystem>().GetAllDamage(uid).DamageDict;
            damage.TryGetValue(_bluntDamageType, out var bluntDamage);
            Assert.That(bluntDamage, Is.EqualTo(FixedPoint2.New(0.5)));
        });
    }

    [Test]
    public async Task CprBelowCenterSegmentDoesNotAdvanceBreathing()
    {
        await AddAtmosphere();
        var target = await SpawnTarget("CprTestHuman");
        await SetCriticalDamage(target);
        await ChangeState(target, MobState.Critical);
        await RunTicks(5);

        await StartCpr(target);
        var status = default(RespiratorStatus);
        await Server.WaitAssertion(() =>
            status = SEntMan.GetComponent<RespiratorComponent>(ToServer(target)).Status);

        await RunSeconds(2f);
        await ClickCpr(target);

        await Server.WaitAssertion(() =>
        {
            var uid = ToServer(target);
            Assert.That(
                SEntMan.GetComponent<CprTargetComponent>(uid).CompressionLevel,
                Is.LessThan(CprTargetComponent.CenterSegmentStart));
            Assert.That(SEntMan.GetComponent<RespiratorComponent>(uid).Status, Is.EqualTo(status));
        });
    }

    [Test]
    public async Task CprStopsWhenTargetLeavesCritical()
    {
        var target = await SpawnTarget("CprTestHuman");
        await SetCriticalDamage(target);
        await ChangeState(target, MobState.Critical);
        await RunTicks(5);

        await StartCpr(target);
        await ChangeState(target, MobState.SoftCritical);
        await RunTicks(2);

        await AssertCprStopped();
    }

    [Test]
    public async Task CprStopsWhenPerformerMoves()
    {
        var target = await SpawnTarget("CprTestHuman");
        await SetCriticalDamage(target);
        await ChangeState(target, MobState.Critical);
        await RunTicks(5);

        await StartCpr(target);
        await MoveEntity(SPlayer, new EntityCoordinates(MapData.Grid, new Vector2(0.5f, 1.5f)));
        await RunTicks(2);
        await AssertCprStopped();
    }

    [Test]
    public async Task CprStopsWhenTargetMoves()
    {
        var target = await SpawnTarget("CprTestHuman");
        await SetCriticalDamage(target);
        await ChangeState(target, MobState.Critical);
        await RunTicks(5);
        await StartCpr(target);

        await MoveEntity(ToServer(target), new EntityCoordinates(MapData.Grid, new Vector2(1.5f, 1.5f)));
        await RunTicks(2);
        await AssertCprStopped();
    }

    [Test]
    public async Task CprClicksForceBreathingOnlyWithBreathableAir()
    {
        var target = await SpawnTarget("CprTestHuman");
        var control = await Spawn("CprTestHuman", PlayerCoords);
        await Server.WaitAssertion(() =>
        {
            var uid = ToServer(target);
            var controlUid = ToServer(control);

            var thresholds = SEntMan.System<MobThresholdSystem>();
            var criticalThreshold = thresholds.GetThresholdForState(uid, MobState.Critical);
            var deathThreshold = thresholds.GetThresholdForState(uid, MobState.Dead);
            var initialDamage = (criticalThreshold + deathThreshold) / 2;

            var asphyxiation = new DamageSpecifier(
                ProtoMan.Index(_asphyxiationDamageType),
                initialDamage);
            var damageableSystem = SEntMan.System<DamageableSystem>();
            damageableSystem.SetDamage(
                (uid, SEntMan.GetComponent<DamageableComponent>(uid)),
                asphyxiation);
            damageableSystem.SetDamage(
                (controlUid, SEntMan.GetComponent<DamageableComponent>(controlUid)),
                asphyxiation);

            SEntMan.System<MobStateSystem>().ChangeMobState(uid, MobState.Critical);
            SEntMan.System<MobStateSystem>().ChangeMobState(controlUid, MobState.Critical);

            var respirator = SEntMan.GetComponent<RespiratorComponent>(uid);
            Assert.That(
                SEntMan.System<RespiratorSystem>().CanMetabolizeInhaledAir((uid, respirator)),
                Is.False);
        });

        await RunTicks(5);
        await StartCpr(target);
        await RunSeconds(2.25f);

        FixedPoint2 afterVacuumDamage = default;
        FixedPoint2 afterVacuumControlDamage = default;
        await Server.WaitAssertion(() =>
        {
            Assert.That(
                SEntMan.GetComponent<RespiratorComponent>(ToServer(target)).Status,
                Is.EqualTo(RespiratorStatus.Exhaling));
            Assert.That(
                SEntMan.GetComponent<RespiratorComponent>(ToServer(control)).Status,
                Is.EqualTo(RespiratorStatus.Inhaling));
            var damageable = SEntMan.System<DamageableSystem>();
            afterVacuumDamage = damageable.GetAllDamage(ToServer(target)).DamageDict["Asphyxiation"];
            afterVacuumControlDamage = damageable.GetAllDamage(ToServer(control)).DamageDict["Asphyxiation"];
        });

        Assert.That(afterVacuumDamage, Is.EqualTo(afterVacuumControlDamage));

        await AddAtmosphere();
        await RunSeconds(2.25f);

        await Server.WaitAssertion(() =>
        {
            var uid = ToServer(target);
            var respirator = SEntMan.GetComponent<RespiratorComponent>(uid);
            Assert.That(
                SEntMan.System<RespiratorSystem>().CanMetabolizeInhaledAir((uid, respirator)),
                Is.True);
        });

        await ClickCpr(target);
        await Server.WaitAssertion(() =>
            Assert.That(
                SEntMan.GetComponent<RespiratorComponent>(ToServer(target)).Status,
                Is.EqualTo(RespiratorStatus.Exhaling)));

        await ClickCpr(target);
        await RunSeconds(1f);
        await ClickCpr(target);
        await RunSeconds(1f);
        await ClickCpr(target);
        await RunSeconds(1f);
        await ClickCpr(target);
        await RunSeconds(2f);

        FixedPoint2 afterBreathableAirDamage = default;
        FixedPoint2 afterBreathableAirControlDamage = default;
        await Server.WaitAssertion(() =>
        {
            var uid = ToServer(target);
            var damageable = SEntMan.System<DamageableSystem>();
            afterBreathableAirDamage = damageable.GetAllDamage(uid).DamageDict["Asphyxiation"];
            afterBreathableAirControlDamage = damageable.GetAllDamage(ToServer(control))
                .DamageDict["Asphyxiation"];
        });

        Assert.That(afterBreathableAirDamage, Is.LessThan(afterBreathableAirControlDamage));

        await Server.WaitAssertion(() =>
        {
            SEntMan.System<AlertsSystem>().ActivateAlert(
                SPlayer,
                ProtoMan.Index(_cprAlert));
        });
        await RunTicks(3);
        await AssertCprStopped();
    }

    private async Task StartCpr(NetEntity target)
    {
        await ClickCpr(target);
        await RunTicks(5);

        await Client.WaitAssertion(() =>
        {
            Assert.That(
                CEntMan.GetComponent<CprSessionComponent>(CPlayer).Target,
                Is.EqualTo(target));
        });

        await Server.WaitAssertion(() =>
            Assert.That(SEntMan.HasComponent<CprSessionComponent>(SPlayer), Is.True));
    }

    private async Task ClickCpr(NetEntity target)
    {
        await Client.WaitAssertion(() =>
            CEntMan.System<SharedInteractionSystem>().InteractHand(CPlayer, ToClient(target)));
        await Server.WaitAssertion(() =>
            InteractSys.InteractHand(SPlayer, ToServer(target)));
    }

    private Task ChangeState(NetEntity target, MobState state) =>
        Server.WaitPost(() => SEntMan.System<MobStateSystem>().ChangeMobState(ToServer(target), state));

    private Task SetCriticalDamage(NetEntity target) =>
        Server.WaitPost(() =>
        {
            var uid = ToServer(target);
            var thresholds = SEntMan.System<MobThresholdSystem>();
            var initialDamage = (
                thresholds.GetThresholdForState(uid, MobState.Critical)
                + thresholds.GetThresholdForState(uid, MobState.Dead)) / 2;
            SEntMan.System<DamageableSystem>().SetDamage(
                (uid, SEntMan.GetComponent<DamageableComponent>(uid)),
                new DamageSpecifier(ProtoMan.Index(_asphyxiationDamageType), initialDamage));
        });

    private Task MoveEntity(EntityUid entity, EntityCoordinates coordinates) =>
        Server.WaitPost(() => SEntMan.System<SharedTransformSystem>().SetCoordinates(entity, coordinates));

    private Task AssertCprStopped() => Server.WaitAssertion(() =>
    {
        Assert.That(SEntMan.HasComponent<CprSessionComponent>(SPlayer), Is.False);
        Assert.That(SEntMan.System<AlertsSystem>().IsShowingAlert(SPlayer, "Cpr"), Is.False);
    });
}
