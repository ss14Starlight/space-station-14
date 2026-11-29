using System.Numerics;
using Content.Shared._Starlight.Cyberspace;
using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared._Starlight.Cyberspace.Events;
using Content.Shared.Actions;
using Content.Shared.Eye;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Physics.Systems;

namespace Content.Server._Starlight.Cyberspace;

public sealed partial class CyberspaceSystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private VisibilitySystem _visibility = default!;
    [Dependency] private SharedEyeSystem _eye = default!;

    [SubscribeLocalEvent]
    private void OnShoot(CyberShootActionEvent args)
    {
        if (args.Handled || !TryGetCasterEye(args, out var eye))
            return;

        var from = _xform.GetMapCoordinates(eye);
        var to = _xform.ToMapCoordinates(args.Target);
        if (from.MapId != to.MapId)
            return;

        var direction = to.Position - from.Position;
        if (direction.LengthSquared() < 0.01f)
            return;

        direction = Vector2.Normalize(direction);
        BreakCloak(eye);

        var projectile = Spawn(args.Projectile, new MapCoordinates(from.Position + direction * 0.4f, from.MapId));
        var comp = EnsureComp<CyberProjectileComponent>(projectile);
        comp.Shooter = eye;
        comp.Faction = eye.Comp.Faction;

        _xform.SetWorldRotation(projectile, direction.ToWorldAngle());
        _physics.SetLinearVelocity(projectile, direction * args.Speed);

        Succeed(args);
    }

    [SubscribeLocalEvent]
    private void OnPulse(CyberPulseActionEvent args)
    {
        if (args.Handled || !TryGetCasterEye(args, out var eye))
            return;

        BreakCloak(eye);
        SpawnEffect(args.Effect, eye, attach: false);
        PlayCyberSound(PulseSound, eye);

        var center = _xform.GetMapCoordinates(eye);
        foreach (var target in _lookup.GetEntitiesInRange<CyberIntegrityComponent>(center, args.Radius))
        {
            if (target.Owner == eye.Owner || !AreHostile(eye.Comp.Faction, target.Comp.Faction))
                continue;

            if (args.RevealCloaked && TryComp<CyberCloakComponent>(target, out var cloak))
            {
                RemoveCloak((target, cloak));
                if (TryGetController(target, out var controller))
                    PopupCyber(controller.Value, Loc.GetString("cyberspace-cloak-revealed"));
            }

            Damage(target, args.Damage, eye);
        }

        Succeed(args);
    }

    [SubscribeLocalEvent]
    private void OnQuarantine(CyberQuarantineActionEvent args)
    {
        if (args.Handled || !TryGetCasterEye(args, out var eye) || !TryPickTarget(args, eye, out var target))
            return;

        BreakCloak(eye);

        var rooted = EnsureComp<CyberRootedComponent>(target);
        var until = _timing.CurTime + args.Duration;
        if (rooted.EndTime < until)
        {
            rooted.EndTime = until;
            Dirty(target.Owner, rooted);
        }

        PlayCyberSound(QuarantineSound, target);
        SpawnEffect(args.Effect, target);
        Succeed(args);
    }

    [SubscribeLocalEvent]
    private void OnOverload(CyberOverloadActionEvent args)
    {
        if (args.Handled || !TryGetCasterEye(args, out var eye) || !TryPickTarget(args, eye, out var target))
            return;

        BreakCloak(eye);

        var overload = EnsureComp<CyberOverloadComponent>(target);
        overload.EndTime = _timing.CurTime + args.Duration;
        overload.NextTick = _timing.CurTime + TimeSpan.FromSeconds(1);
        overload.DamagePerSecond = args.DamagePerSecond;
        overload.SpeedMultiplier = args.SpeedMultiplier;
        overload.Source = eye;
        Dirty(target.Owner, overload);

        SpawnEffect(args.Effect, target);
        PlayCyberSound(OverloadSound, target);
        Succeed(args);
    }

    [SubscribeLocalEvent]
    private void OnDisconnectAbility(CyberDisconnectActionEvent args)
    {
        if (args.Handled || !TryGetCasterEye(args, out var eye) || !TryPickTarget(args, eye, out var target))
            return;

        BreakCloak(eye);
        Disconnect(target, args.LockoutDuration, shock: false);
        Succeed(args);
    }

    [SubscribeLocalEvent]
    private void OnHoneypot(CyberHoneypotActionEvent args)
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

        var zone = Spawn(args.Zone, new MapCoordinates(from.Position + offset, from.MapId));
        EnsureComp<CyberBarrierComponent>(zone).Faction = eye.Comp.Faction;
        EnsureComp<CyberHoneypotComponent>(zone).Faction = eye.Comp.Faction;
        PlayCyberSound(HoneypotSound, zone);

        Succeed(args);
    }

    [SubscribeLocalEvent]
    private void OnCloak(CyberCloakActionEvent args)
    {
        if (args.Handled || !TryGetCasterEye(args, out var eye) || !TryComp<VisibilityComponent>(eye, out var visibility))
            return;

        if (!TryComp<CyberCloakComponent>(eye, out var cloak))
        {
            PlayCyberSound(CloakSound, eye);
            SpawnEffect(args.Effect, eye, attach: false);
            cloak = AddComp<CyberCloakComponent>(eye);
            cloak.OriginalLayer = visibility.Layer;
            _visibility.SetLayer((eye, visibility), (ushort) VisibilityFlags.NetCloak);
        }

        cloak.EndTime = _timing.CurTime + args.Duration;
        Dirty(eye.Owner, cloak);

        if (TryGetController(eye, out var controller))
            _eye.RefreshVisibilityMask(controller.Value);

        Succeed(args);
    }

    [SubscribeLocalEvent]
    private void OnShield(CyberShieldActionEvent args)
    {
        if (args.Handled || !TryGetCasterEye(args, out var eye))
            return;

        BreakCloak(eye);

        var shield = EnsureComp<CyberShieldComponent>(eye);
        shield.EndTime = _timing.CurTime + args.Duration;
        Dirty(eye.Owner, shield);
        SpawnEffect(args.Effect, eye);
        PlayCyberSound(ShieldSound, eye);

        Succeed(args);
    }

    private bool TryGetCasterEye(BaseActionEvent args, out Entity<CyberIntegrityComponent> eye)
    {
        if (!TryGetEye(args.Performer, out eye))
            return false;

        if (!IsLockedOut(args.Performer))
            return CanPay(args);

        PopupCyber(args.Performer, Loc.GetString("cyberspace-locked-out"));
        return false;
    }

    /// <summary>
    /// Picks the hostile eye closest to the clicked point that the caster can reach.
    /// </summary>
    private bool TryPickTarget(CyberTargetedActionEvent args, Entity<CyberIntegrityComponent> caster, out Entity<CyberIntegrityComponent> target)
    {
        target = default;

        var casterPos = _xform.GetMapCoordinates(caster);
        var click = _xform.ToMapCoordinates(args.Target);
        if (casterPos.MapId != click.MapId)
            return false;

        var bestDistance = float.MaxValue;
        foreach (var candidate in _lookup.GetEntitiesInRange<CyberIntegrityComponent>(click, args.PickRadius))
        {
            if (candidate.Owner == caster.Owner || !AreHostile(caster.Comp.Faction, candidate.Comp.Faction))
                continue;

            if (args.TargetFactions != null && !args.TargetFactions.Contains(candidate.Comp.Faction))
                continue;

            // The caster cannot see a cloaked eye, so it cannot aim at it either.
            if (HasComp<CyberCloakComponent>(candidate))
                continue;

            var position = _xform.GetMapCoordinates(candidate).Position;
            if ((position - casterPos.Position).Length() > args.Range)
                continue;

            var distance = (position - click.Position).LengthSquared();
            if (distance >= bestDistance)
                continue;

            bestDistance = distance;
            target = candidate;
        }

        if (target.Owner.Valid)
            return true;

        PopupCyber(args.Performer, Loc.GetString("cyberspace-no-target"));
        return false;
    }

    private void BreakCloak(EntityUid eye)
    {
        if (TryComp<CyberCloakComponent>(eye, out var cloak))
            RemoveCloak((eye, cloak));
    }

    private void RemoveCloak(Entity<CyberCloakComponent> ent)
    {
        if (TryComp<VisibilityComponent>(ent, out var visibility))
            _visibility.SetLayer((ent, visibility), (ushort) ent.Comp.OriginalLayer);

        RemComp<CyberCloakComponent>(ent);

        if (TryGetController(ent, out var controller))
            _eye.RefreshVisibilityMask(controller.Value);
    }
}
