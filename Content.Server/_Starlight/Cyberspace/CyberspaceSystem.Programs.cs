using System.Numerics;
using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared._Starlight.Cyberspace.Events;
using Content.Shared._Starlight.Cyberspace.Hacking;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.Map;

namespace Content.Server._Starlight.Cyberspace;

public sealed partial class CyberspaceSystem
{
    private static readonly SoundSpecifier DeploySound = new SoundPathSpecifier("/Audio/Machines/reclaimer_startup.ogg", AudioParams.Default.WithVolume(-6f));
    private static readonly SoundSpecifier ProgramFireSound = new SoundPathSpecifier("/Audio/Machines/quickbeep.ogg", AudioParams.Default.WithVolume(-10f).WithVariation(0.2f));

    /// <summary>
    /// Devices a worm goes after when it has nothing to shoot. Same set the infect hack works on.
    /// </summary>
    private static readonly EntityWhitelist WormTargets = new()
    {
        Components = ["Apc", "SurveillanceCamera", "AirAlarm", "VendingMachine"],
    };

    private const float WormInfectReach = 0.8f;
    private const float WormSearchRadius = 8f;

    [SubscribeLocalEvent]
    private void OnDeployProgram(CyberDeployProgramActionEvent args)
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

        BreakCloak(eye);

        var program = Spawn(args.Program, new MapCoordinates(from.Position + offset, from.MapId));
        if (TryComp<CyberProgramComponent>(program, out var comp))
        {
            comp.Deployer = args.Performer;
            if (TryGetRig(args.Performer, out var rig))
                comp.Rig = rig.Value;
        }

        if (TryComp<CyberIntegrityComponent>(program, out var integrity))
        {
            integrity.Faction = eye.Comp.Faction;
            Dirty(program, integrity);
        }

        PlayCyberSound(DeploySound, program);
        Succeed(args);
    }

    private void UpdatePrograms(TimeSpan now)
    {
        var query = EntityQueryEnumerator<CyberProgramComponent, CyberIntegrityComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var program, out var integrity, out var xform))
        {
            var position = _xform.GetMapCoordinates(xform);
            var target = FindHostileNear(position, program.Range, (uid, integrity));

            if (target is { } enemy)
            {
                var toEnemy = _xform.GetWorldPosition(enemy) - position.Position;
                Steer(uid, program, toEnemy, program.KeepDistance);

                if (now >= program.NextFire)
                {
                    program.NextFire = now + program.FireInterval;
                    FireProgram(uid, program, integrity, position, toEnemy, enemy);
                }

                continue;
            }

            if (!program.InfectsDevices || program.Rig is not { } rigUid || !TryComp<CyberRigComponent>(rigUid, out var rig))
            {
                Steer(uid, program, Vector2.Zero, 0f);
                continue;
            }

            // Nothing to fight: crawl to the nearest clean device and infect it.
            if (program.InfectTarget is not { } device || TerminatingOrDeleted(device) || HasComp<CyberInfectedComponent>(device))
                program.InfectTarget = device = FindInfectTarget(position) ?? EntityUid.Invalid;

            if (!device.Valid)
            {
                Steer(uid, program, Vector2.Zero, 0f);
                continue;
            }

            var toDevice = _xform.GetWorldPosition(device) - position.Position;
            if (toDevice.Length() > WormInfectReach)
            {
                Steer(uid, program, toDevice, 0f);
                continue;
            }

            Steer(uid, program, Vector2.Zero, 0f);
            program.InfectTarget = null;
            if (CountNodes((rigUid, rig)) < rig.MaxNodes && Infect((rigUid, rig), device))
            {
                Spawn(HackCompleteEffect, _xform.GetMapCoordinates(device));
                PlayCyberSound(HackCompleteSound, device);
                SendIntrusionPing(device, integrity.Faction);
            }
        }
    }

    private EntityUid? FindInfectTarget(MapCoordinates position)
    {
        EntityUid? best = null;
        var bestDistance = float.MaxValue;
        foreach (var candidate in _lookup.GetEntitiesInRange(position, WormSearchRadius))
        {
            if (HasComp<CyberInfectedComponent>(candidate) || !_whitelist.IsWhitelistPass(WormTargets, candidate))
                continue;

            var distance = (_xform.GetMapCoordinates(candidate).Position - position.Position).LengthSquared();
            if (distance >= bestDistance)
                continue;

            bestDistance = distance;
            best = candidate;
        }

        return best;
    }

    /// <summary>
    /// Moves a program towards <paramref name="direction"/>, stopping <paramref name="keepDistance"/> short of it.
    /// </summary>
    private void Steer(EntityUid uid, CyberProgramComponent program, Vector2 direction, float keepDistance)
    {
        if (program.MoveSpeed <= 0f)
            return;

        var distance = direction.Length();
        var velocity = distance > keepDistance + 0.3f
            ? direction / distance * program.MoveSpeed
            : Vector2.Zero;

        _physics.SetLinearVelocity(uid, velocity);
    }

    private void FireProgram(EntityUid uid, CyberProgramComponent program, CyberIntegrityComponent integrity, MapCoordinates from, Vector2 toEnemy, EntityUid enemy)
    {
        if (toEnemy.LengthSquared() < 0.01f)
            return;

        var direction = Vector2.Normalize(toEnemy);
        var projectile = Spawn(program.Projectile, new MapCoordinates(from.Position + direction * 0.4f, from.MapId));
        var comp = EnsureComp<CyberProjectileComponent>(projectile);
        comp.Shooter = uid;
        comp.Faction = integrity.Faction;

        var homing = EnsureComp<CyberHomingComponent>(projectile);
        homing.Target = enemy;
        homing.Speed = program.ProjectileSpeed;
        homing.HomingStart = _timing.CurTime;

        _xform.SetWorldRotation(projectile, direction.ToWorldAngle());
        _physics.SetLinearVelocity(projectile, direction * program.ProjectileSpeed);
        PlayCyberSound(ProgramFireSound, uid);
    }
}
