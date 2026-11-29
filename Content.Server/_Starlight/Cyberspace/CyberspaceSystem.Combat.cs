using System.Numerics;
using Content.Shared.Store.Components;
using Content.Shared._Starlight.Computers.RemoteEye.Components;
using Content.Shared._Starlight.Cyberspace;
using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared._Starlight.Cyberspace.Events;
using Content.Shared._Starlight.Cyberspace.Hacking;
using Content.Shared.Access.Components;
using Content.Shared.Atmos.Monitor.Components;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.Doors.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Store;
using Content.Shared.VendingMachines;
using Content.Server.Atmos.Monitor.Components;
using Content.Server.Power.Components;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Cyberspace;

public sealed partial class CyberspaceSystem
{
    [Dependency] private Content.Server.Actions.ActionsSystem _actions = default!;

    private static readonly ProtoId<CurrencyPrototype> AiCurrency = "CyberClearance";
    private const float CounterHackSteal = 0.25f;
    private static readonly TimeSpan CounterHackExposure = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan BeamTick = TimeSpan.FromSeconds(0.25);
    private static readonly TimeSpan HomingDelay = TimeSpan.FromSeconds(0.12);
    private static readonly SoundSpecifier SwarmSound = new SoundPathSpecifier("/Audio/Machines/quickbeep.ogg", AudioParams.Default.WithVolume(-4f).WithVariation(0.1f));
    private static readonly SoundSpecifier BeamSound = new SoundPathSpecifier("/Audio/Machines/scan_loop.ogg", AudioParams.Default.WithVolume(-6f));
    private static readonly SoundSpecifier TraceDoneSound = new SoundPathSpecifier("/Audio/Machines/scan_finish.ogg");
    private static readonly SoundSpecifier RestoreSound = new SoundPathSpecifier("/Audio/Machines/boltsup.ogg");
    private static readonly SoundSpecifier BombSound = new SoundPathSpecifier("/Audio/Effects/tesla_collapse.ogg", AudioParams.Default.WithVolume(-4f));

    // AI clearance rewards for actually fighting the intruder.
    private const int ClearanceForInterrupt = 3;
    private const int ClearanceForDisconnect = 10;
    private const int ClearanceForRestore = 3;
    private const int ClearanceForTrace = 15;

    #region Hacker swarm

    [SubscribeLocalEvent]
    private void OnSwarm(CyberSwarmActionEvent args)
    {
        if (args.Handled || !TryGetCasterEye(args, out var eye))
            return;

        var from = _xform.GetMapCoordinates(eye);
        var click = _xform.ToMapCoordinates(args.Target);
        if (from.MapId != click.MapId)
            return;

        var aim = click.Position - from.Position;
        if (aim.LengthSquared() < 0.01f)
            return;

        aim = Vector2.Normalize(aim);
        var target = FindHostileNear(click, args.LockRadius, eye);

        BreakCloak(eye);

        for (var i = 0; i < args.Count; i++)
        {
            // Spread the packets evenly over the fan, the homing pulls them back together.
            var t = args.Count == 1 ? 0.5f : i / (float) (args.Count - 1);
            var angle = MathHelper.DegreesToRadians((t - 0.5f) * args.Spread);
            var direction = new Angle(angle).RotateVec(aim);

            var projectile = Spawn(args.Projectile, new MapCoordinates(from.Position + direction * 0.3f, from.MapId));
            var comp = EnsureComp<CyberProjectileComponent>(projectile);
            comp.Shooter = eye;
            comp.Faction = eye.Comp.Faction;

            var homing = EnsureComp<CyberHomingComponent>(projectile);
            homing.Target = target;
            homing.Speed = args.Speed;
            homing.HomingStart = _timing.CurTime + HomingDelay;

            _xform.SetWorldRotation(projectile, direction.ToWorldAngle());
            _physics.SetLinearVelocity(projectile, direction * args.Speed);
        }

        PlayCyberSound(SwarmSound, eye);
        Succeed(args);
    }

    private EntityUid? FindHostileNear(MapCoordinates point, float radius, Entity<CyberIntegrityComponent> caster)
    {
        EntityUid? best = null;
        var bestDistance = float.MaxValue;
        foreach (var candidate in _lookup.GetEntitiesInRange<CyberIntegrityComponent>(point, radius))
        {
            if (candidate.Owner == caster.Owner
                || !AreHostile(caster.Comp.Faction, candidate.Comp.Faction)
                || HasComp<CyberCloakComponent>(candidate))
                continue;

            var distance = (_xform.GetMapCoordinates(candidate).Position - point.Position).LengthSquared();
            if (distance >= bestDistance)
                continue;

            bestDistance = distance;
            best = candidate;
        }

        return best;
    }

    private void UpdateHoming(float frameTime)
    {
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<CyberHomingComponent, PhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var homing, out var physics, out var xform))
        {
            if (now < homing.HomingStart || homing.Target is not { } target)
                continue;

            if (TerminatingOrDeleted(target) || HasComp<CyberCloakComponent>(target))
            {
                homing.Target = null;
                continue;
            }

            var toTarget = _xform.GetWorldPosition(target) - _xform.GetWorldPosition(xform);
            if (toTarget.LengthSquared() < 0.0001f)
                continue;

            var velocity = physics.LinearVelocity;
            var current = velocity.LengthSquared() > 0.0001f ? velocity.ToWorldAngle() : toTarget.ToWorldAngle();
            var wanted = toTarget.ToWorldAngle();
            var diff = Angle.ShortestDistance(current, wanted);
            var maxTurn = MathHelper.DegreesToRadians(homing.TurnRate) * frameTime;
            var turn = Math.Clamp(diff.Theta, -maxTurn, maxTurn);
            var heading = new Angle(current.Theta + turn);

            _physics.SetLinearVelocity(uid, heading.ToWorldVec() * homing.Speed, body: physics);
            _xform.SetWorldRotation(uid, heading);
        }
    }

    #endregion

    #region AI beam and trace

    [SubscribeLocalEvent]
    private void OnBeam(CyberBeamActionEvent args)
    {
        if (args.Handled || !TryGetCasterEye(args, out var eye) || !TryPickTarget(args, eye, out var target))
            return;

        StartBeam(eye, target, CyberBeamKind.Attack, args.Duration, args.DamagePerSecond, args.ComputePerSecond, args.Range + 2f);
        PlayCyberSound(BeamSound, eye);
        Succeed(args);
    }

    [SubscribeLocalEvent]
    private void OnTrace(CyberTraceActionEvent args)
    {
        if (args.Handled || !TryGetCasterEye(args, out var eye) || !TryPickTarget(args, eye, out var target))
            return;

        StartBeam(eye, target, CyberBeamKind.Trace, args.Duration, 0f, 0f, args.Range + 2f);
        PopupCyber(args.Performer, Loc.GetString("cyberspace-trace-started"));
        if (TryGetController(target, out var victim))
            PopupCyber(victim.Value, Loc.GetString("cyberspace-trace-warning"));

        PlayCyberSound(BeamSound, eye);
        Succeed(args);
    }

    private void StartBeam(Entity<CyberIntegrityComponent> eye, EntityUid target, CyberBeamKind kind, TimeSpan duration, float dps, float computePerSecond, float maxRange)
    {
        var beam = EnsureComp<CyberBeamComponent>(eye);
        beam.Target = target;
        beam.Kind = kind;
        beam.EndTime = _timing.CurTime + duration;
        beam.NextTick = _timing.CurTime + BeamTick;
        beam.DamagePerSecond = dps;
        beam.ComputePerSecond = computePerSecond;
        beam.MaxRange = maxRange;
        Dirty(eye.Owner, beam);
    }

    private void UpdateBeams(TimeSpan now)
    {
        var query = EntityQueryEnumerator<CyberBeamComponent, CyberIntegrityComponent>();
        while (query.MoveNext(out var uid, out var beam, out var integrity))
        {
            if (TerminatingOrDeleted(beam.Target)
                || HasComp<CyberCloakComponent>(beam.Target)
                || !_xform.InRange(uid, beam.Target, beam.MaxRange)
                || !TryComp<CyberIntegrityComponent>(beam.Target, out var targetIntegrity))
            {
                BreakBeam(uid);
                continue;
            }

            if (now >= beam.EndTime)
            {
                if (beam.Kind == CyberBeamKind.Trace)
                    CompleteTrace(uid, beam.Target);

                RemComp<CyberBeamComponent>(uid);
                continue;
            }

            if (now < beam.NextTick)
                continue;

            beam.NextTick = now + BeamTick;
            var seconds = (float) BeamTick.TotalSeconds;

            if (beam.ComputePerSecond > 0f
                && TryGetController(uid, out var controller)
                && TryComp<CyberComputeComponent>(controller, out var compute))
            {
                var cost = beam.ComputePerSecond * seconds;
                if (compute.Compute < cost)
                {
                    PopupCyber(controller.Value, Loc.GetString("cyberspace-no-compute"));
                    BreakBeam(uid);
                    continue;
                }

                compute.Compute -= cost;
                Dirty(controller.Value, compute);
            }

            if (beam.DamagePerSecond > 0f)
                Damage((beam.Target, targetIntegrity), beam.DamagePerSecond * seconds, uid);
        }
    }

    private void BreakBeam(EntityUid eye)
    {
        if (RemComp<CyberBeamComponent>(eye) && TryGetController(eye, out var controller))
            PopupCyber(controller.Value, Loc.GetString("cyberspace-beam-broken"));
    }

    /// <summary>
    /// Counter-hack: the AI steals part of the rig's data and leaves the rig exposed for a while.
    /// </summary>
    private void CompleteTrace(EntityUid aiEye, EntityUid target)
    {
        if (!TryGetController(aiEye, out var ai) || !TryGetController(target, out var hacker))
            return;

        if (!TryGetRig(hacker.Value, out var rig) || !TryComp<StoreComponent>(rig.Value, out var store))
        {
            PopupCyber(ai.Value, Loc.GetString("cyberspace-trace-nothing"));
            return;
        }

        var stolen = 0;
        if (store.Balance.TryGetValue(rig.Value.Comp.Currency, out var balance))
        {
            stolen = (int) (balance.Float() * CounterHackSteal);
            store.Balance[rig.Value.Comp.Currency] = balance - stolen;
            _store.UpdateUserInterface(hacker.Value, rig.Value, store);
        }

        rig.Value.Comp.ExposedUntil = _timing.CurTime + CounterHackExposure;

        PopupCyber(ai.Value, Loc.GetString("cyberspace-trace-done", ("data", stolen)));
        PopupCyber(hacker.Value, Loc.GetString("cyberspace-trace-exposed", ("data", stolen), ("seconds", (int) CounterHackExposure.TotalSeconds)));
        PlayPersonalSound(OverheatSound, hacker.Value);
        PlayCyberSound(TraceDoneSound, aiEye);
        GiveClearance(ai.Value, ClearanceForTrace + stolen / 2);
    }

    #endregion

    #region AI restore

    [SubscribeLocalEvent]
    private void OnRestore(CyberRestoreActionEvent args)
    {
        if (args.Handled || !TryGetCasterEye(args, out var eye))
            return;

        var eyePos = _xform.GetMapCoordinates(eye);
        var click = _xform.ToMapCoordinates(args.Target);
        if (eyePos.MapId != click.MapId)
            return;

        // Malware first: a botnet node is the bigger threat.
        if (TryCleanNear(args.Performer, click, eyePos, args.Range, args.PickRadius))
        {
            Succeed(args);
            return;
        }

        foreach (var candidate in _lookup.GetEntitiesInRange<CyberHackedComponent>(click, args.PickRadius))
        {
            if (!candidate.Comp.Active
                || (_xform.GetMapCoordinates(candidate).Position - eyePos.Position).Length() > args.Range
                || candidate.Comp.Hack is not { } hackId
                || !_proto.TryIndex(hackId, out var hack))
                continue;

            if (!UndoHack(hack.Effect, candidate))
            {
                PopupCyber(args.Performer, Loc.GetString("cyberspace-restore-impossible"));
                return;
            }

            candidate.Comp.Active = false;
            Spawn(HackCompleteRestoreEffect, _xform.GetMapCoordinates(candidate));
            PlayCyberSound(RestoreSound, candidate);
            PopupCyber(args.Performer, Loc.GetString("cyberspace-restore-done"));
            GiveClearance(args.Performer, ClearanceForRestore);
            Succeed(args);
            return;
        }

        PopupCyber(args.Performer, Loc.GetString("cyberspace-restore-no-target"));
    }

    private static readonly EntProtoId HackCompleteRestoreEffect = "CyberEffectRestore";

    private bool UndoHack(CyberHackEffect effect, EntityUid target)
    {
        switch (effect)
        {
            case CyberHackApcBreakerEffect { Enable: false }:
                if (!TryComp<ApcComponent>(target, out var apc) || apc.MainBreakerEnabled)
                    return false;
                _apc.ApcToggleBreaker(target);
                return true;

            case CyberHackAirAlarmEffect:
                if (!TryComp<AirAlarmComponent>(target, out var alarm) || !TryComp<DeviceNetworkComponent>(target, out var net))
                    return false;
                alarm.AutoMode = true;
                _airAlarm.SetMode(target, net.Address, AirAlarmMode.Filtering, false, alarm);
                return true;

            case CyberHackJamDoorEffect:
                return RemComp<CyberJammedDoorComponent>(target);

            case CyberHackBoltEffect:
                return TryComp<DoorBoltComponent>(target, out var bolt) && _door.TrySetBoltDown((target, bolt), false);

            case CyberHackVendorFreeEffect:
                if (!TryComp<VendingMachineComponent>(target, out var vend))
                    return false;
                vend.ShowPrices = true;
                Dirty(target, vend);
                if (TryComp<AccessReaderComponent>(target, out var reader))
                    _accessReader.SetActive((target, reader), true);
                return true;
        }

        // Stolen money, forged records and thrown items cannot be taken back from the net.
        return false;
    }

    #endregion

    #region Logic bomb

    [SubscribeLocalEvent]
    private void OnLogicBomb(CyberLogicBombActionEvent args)
    {
        if (args.Handled || !TryGetCasterEye(args, out var eye))
            return;

        var from = _xform.GetMapCoordinates(eye);
        var to = _xform.ToMapCoordinates(args.Target);
        if (from.MapId != to.MapId)
            return;

        var offset = to.Position - from.Position;
        if (offset.Length() > args.Range)
            offset = Vector2.Normalize(offset) * args.Range;

        var bomb = Spawn(args.Bomb, new MapCoordinates(from.Position + offset, from.MapId));
        var comp = EnsureComp<CyberLogicBombComponent>(bomb);
        comp.Faction = eye.Comp.Faction;
        comp.ArmTime = _timing.CurTime + TimeSpan.FromSeconds(1);

        Succeed(args);
    }

    private void UpdateLogicBombs(TimeSpan now)
    {
        var query = EntityQueryEnumerator<CyberLogicBombComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var bomb, out var xform))
        {
            if (now < bomb.ArmTime)
                continue;

            var center = _xform.GetMapCoordinates(xform);
            var triggered = false;
            foreach (var eye in _lookup.GetEntitiesInRange<CyberIntegrityComponent>(center, bomb.TriggerRadius))
            {
                if (AreHostile(bomb.Faction, eye.Comp.Faction))
                {
                    triggered = true;
                    break;
                }
            }

            if (!triggered)
                continue;

            foreach (var eye in _lookup.GetEntitiesInRange<CyberIntegrityComponent>(center, bomb.BlastRadius))
            {
                if (!AreHostile(bomb.Faction, eye.Comp.Faction))
                    continue;

                if (TryComp<CyberCloakComponent>(eye, out var cloak))
                    RemoveCloak((eye, cloak));

                var rooted = EnsureComp<CyberRootedComponent>(eye);
                var until = now + bomb.RootDuration;
                if (rooted.EndTime < until)
                {
                    rooted.EndTime = until;
                    Dirty(eye.Owner, rooted);
                }

                Damage(eye, bomb.Damage);
            }

            if (bomb.BlastEffect is { } effect)
                Spawn(effect, center);

            PlayCyberSound(BombSound, uid);
            QueueDel(uid);
        }
    }

    #endregion

    #region AI store

    /// <summary>
    /// Pays the AI when its hit stopped a hack or threw a syndicate eye out of the net.
    /// </summary>
    private void RewardDefender(EntityUid? source, Entity<CyberIntegrityComponent> victim, int amount)
    {
        if (victim.Comp.Faction != CyberFaction.Syndicate
            || source is not { } sourceEye
            || !TryComp<CyberIntegrityComponent>(sourceEye, out var sourceIntegrity)
            || sourceIntegrity.Faction != CyberFaction.Station)
            return;

        // A sentry earns for the AI that deployed it.
        var ai = TryComp<CyberProgramComponent>(sourceEye, out var program) ? program.Deployer : null;
        if (ai == null && TryGetController(sourceEye, out var controller))
            ai = controller;

        if (ai != null)
            GiveClearance(ai.Value, amount);
    }

    private void GiveClearance(EntityUid ai, int amount)
    {
        if (amount <= 0 || !HasComp<CyberComputeComponent>(ai))
            return;

        _store.TryAddCurrency(new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> { { AiCurrency, amount } }, ai);
        PopupCyber(ai, Loc.GetString("cyberspace-clearance-gained", ("amount", amount)));
    }

    [SubscribeLocalEvent]
    private void OnAiUpgrade(Entity<CyberComputeComponent> ai, ref CyberAiUpgradeEvent args)
    {
        var upgrades = EnsureComp<CyberAiUpgradesComponent>(ai);
        upgrades.IntegrityBonus += args.IntegrityBonus;

        ai.Comp.MaxCompute += args.ComputeBonus;
        ai.Comp.Compute += args.ComputeBonus;
        ai.Comp.CoveredRegen += args.ComputeRegenBonus;
        ai.Comp.UncoveredRegen += args.ComputeRegenBonus / 4f;
        Dirty(ai);

        if (args.Action is { } action && !upgrades.UnlockedActions.Contains(action))
        {
            upgrades.UnlockedActions.Add(action);
            EntityUid? actionEntity = null;
            if (_actions.AddAction(ai, ref actionEntity, action) && actionEntity != null)
                upgrades.ActionEntities[action] = actionEntity.Value;
        }
    }

    /// <summary>
    /// Keeps the AI eye's integrity in line with bought upgrades. AI eyes are replaced often, so this is checked every tick.
    /// </summary>
    private void SyncAiEyeUpgrades(Entity<CyberComputeComponent> ai)
    {
        if (!TryComp<CyberAiUpgradesComponent>(ai, out var upgrades) || !TryGetEye(ai, out var eye))
            return;

        var missing = upgrades.IntegrityBonus - eye.Comp.UpgradeBonus;
        if (MathHelper.CloseTo(missing, 0f))
            return;

        eye.Comp.UpgradeBonus = upgrades.IntegrityBonus;
        eye.Comp.MaxIntegrity += missing;
        eye.Comp.Integrity += missing;
        Dirty(eye);
    }

    #endregion
}
