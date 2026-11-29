using Content.Shared._Starlight.Cyberspace.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;

namespace Content.Server._Starlight.Cyberspace;

public sealed partial class CyberspaceSystem
{
    [SubscribeLocalEvent]
    private void OnProjectileCollide(Entity<CyberProjectileComponent> ent, ref StartCollideEvent args)
    {
        if (TerminatingOrDeleted(ent) || EntityManager.IsQueuedForDeletion(ent))
            return;

        var other = args.OtherEntity;

        if (TryComp<CyberBarrierComponent>(other, out var barrier))
        {
            // Own firewalls let friendly fire through.
            if (!AreHostile(barrier.Faction, ent.Comp.Faction))
                return;

            Impact(ent);
            return;
        }

        if (!TryComp<CyberIntegrityComponent>(other, out var integrity)
            || other == ent.Comp.Shooter
            || !AreHostile(ent.Comp.Faction, integrity.Faction))
            return;

        if (HasComp<CyberShieldComponent>(other) && TryComp<PhysicsComponent>(ent, out var physics))
        {
            var velocity = -physics.LinearVelocity;
            _physics.SetLinearVelocity(ent, velocity, body: physics);
            _xform.SetWorldRotation(ent, velocity.ToWorldAngle());
            ent.Comp.Shooter = other;
            ent.Comp.Faction = integrity.Faction;
            PlayCyberSound(ReflectSound, other);
            SpawnEffect(ent.Comp.ImpactEffect, other, attach: false);
            return;
        }

        // The impact uses the shooter colour, so it is clear who hit whom.
        SpawnEffect(ent.Comp.ImpactEffect, other, attach: false);
        Damage((other, integrity), ent.Comp.Damage, ent.Comp.Shooter);
        QueueDel(ent);
    }

    private void Impact(Entity<CyberProjectileComponent> ent)
    {
        SpawnEffect(ent.Comp.ImpactEffect, ent, attach: false);
        QueueDel(ent);
    }
}
