using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared.Movement.Systems;

namespace Content.Server._Starlight.Cyberspace;

public sealed partial class CyberspaceSystem
{
    [Dependency] private MovementSpeedModifierSystem _moveSpeed = default!;

    private static readonly TimeSpan HoneypotInterval = TimeSpan.FromSeconds(0.2);

    /// <summary>
    /// The slow lasts a bit longer than the update interval so it does not flicker while the eye stays inside.
    /// </summary>
    private static readonly TimeSpan HoneypotSlowLinger = TimeSpan.FromSeconds(0.35);

    private void UpdateHoneypots(TimeSpan now)
    {
        var zones = EntityQueryEnumerator<CyberHoneypotComponent, TransformComponent>();
        while (zones.MoveNext(out _, out var zone, out var xform))
        {
            if (now < zone.NextUpdate)
                continue;

            zone.NextUpdate = now + HoneypotInterval;

            var center = _xform.GetMapCoordinates(xform);
            foreach (var eye in _lookup.GetEntitiesInRange<CyberIntegrityComponent>(center, zone.Radius))
            {
                if (!AreHostile(zone.Faction, eye.Comp.Faction))
                    continue;

                if (zone.Snared.Add(eye.Owner))
                {
                    var rooted = EnsureComp<CyberRootedComponent>(eye);
                    var until = now + zone.SnareDuration;
                    if (rooted.EndTime < until)
                    {
                        rooted.EndTime = until;
                        Dirty(eye.Owner, rooted);
                    }

                    PlayCyberSound(QuarantineSound, eye);
                }

                // A honeypot shows everyone who walks into it.
                if (TryComp<CyberCloakComponent>(eye, out var cloak))
                    RemoveCloak((eye, cloak));

                var slowed = EnsureComp<CyberSlowedComponent>(eye);
                slowed.EndTime = now + HoneypotSlowLinger;
                if (!MathHelper.CloseTo(slowed.SpeedMultiplier, zone.SpeedMultiplier))
                {
                    slowed.SpeedMultiplier = zone.SpeedMultiplier;
                    _moveSpeed.RefreshMovementSpeedModifiers(eye);
                }

                Dirty(eye.Owner, slowed);
            }
        }

        var slowedQuery = EntityQueryEnumerator<CyberSlowedComponent>();
        while (slowedQuery.MoveNext(out var uid, out var slowed))
        {
            if (now >= slowed.EndTime)
                RemCompDeferred<CyberSlowedComponent>(uid);
        }
    }
}
