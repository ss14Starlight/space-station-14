using System.Numerics;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared._Starlight.Actions.Components;
using Content.Shared._Starlight.Actions.Events;
using Content.Shared._Starlight.Computers.RemoteControl;
using Content.Shared.Charges.Systems;
using Content.Shared.Chat;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Effects;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs.Components;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Map;
using Robust.Shared.Physics.Events;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._Starlight.Actions.EntitySystems;

public sealed partial class FelionoidPounceSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private SharedActionsSystem _action = default!;
    [Dependency] private SharedChargesSystem _charges = default!;
    [Dependency] private SharedChatSystem _chat = default!;
    [Dependency] private SharedColorFlashEffectSystem _colorFlash = default!;
    [Dependency] private SharedCombatModeSystem _combatMode = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private MeleeSoundSystem _meleeSound = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private ThrownItemSystem _thrown = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly TimeSpan _pounceTimeout = TimeSpan.FromSeconds(2);

    [SubscribeLocalEvent]
    private void OnStartup(EntityUid uid, FelionoidPounceComponent comp, ComponentStartup ev)
        => _action.AddAction(uid, ref comp.ActionEntity, comp.Action);
    [SubscribeLocalEvent]
    private void OnShutdown(EntityUid uid, FelionoidPounceComponent comp, ComponentShutdown ev)
    {
        _action.RemoveAction(uid, comp.ActionEntity);
        comp.Pouncing = false;
        comp.PounceStopThrowPending = false;
        comp.PouncePendingHitTarget = null;
        comp.PounceEndTime = TimeSpan.Zero;
    }

    [SubscribeLocalEvent]
    private void OnPounceAction(FelionoidPounceActionEvent ev)
    {
        if (ev.Handled)
            return;

        var uid = ev.Performer;
        if (!TryComp<FelionoidPounceComponent>(uid, out var comp)
            || comp.Pouncing)
            return;

        var target = _transform.ToMapCoordinates(ev.Target);
        if (!TryGetPounceDirection(uid, comp, target, out _))
            return;

        var doAfter = new DoAfterArgs(
            EntityManager,
            uid,
            comp.PounceDelay,
            new FelionoidPounceDoAfterEvent(target),
            uid)
        {
            BreakOnMove = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        ev.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnPounceDoAfter(Entity<FelionoidPounceComponent> ent, ref FelionoidPounceDoAfterEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (args.Cancelled || !TryPounce(ent.Owner, ent.Comp, args.Destination))
            RefundPounce(ent.Comp);
    }

    [SubscribeLocalEvent]
    private void OnPounceCollide(Entity<FelionoidPounceComponent> ent, ref StartCollideEvent args)
    {
        var comp = ent.Comp;
        var target = args.OtherEntity;
        if (!comp.Pouncing
            || target == ent.Owner
            || !Exists(target)
            || !HasComp<MobStateComponent>(target))
            return;

        comp.Pouncing = false;
        // Defer impact handling and StopThrow until the physics contact pass completes.
        comp.PounceStopThrowPending = true;
        comp.PouncePendingHitTarget = target;
        comp.PounceEndTime = TimeSpan.Zero;
        Dirty(ent.Owner, comp);
    }

    private void ResolvePounceHit(EntityUid pouncer, FelionoidPounceComponent comp, EntityUid target)
    {
        if (!Exists(target) || !HasComp<MobStateComponent>(target))
            return;

        _chat.TryEmoteWithoutChat(target, "Scream");
        var inCombatMode = _combatMode.IsInCombatMode(pouncer);
        if (inCombatMode)
            ApplyPounceClawEffects(pouncer, target);
        else if (_hands.TryPickupAnyHand(target, pouncer, animate: false))
            return;

        KnockdownPouncer(pouncer, comp);
        _stun.TryKnockdown(target, TimeSpan.FromSeconds(comp.KnockdownDuration), force: false);
    }

    private void ApplyPounceClawEffects(EntityUid attacker, EntityUid target)
    {
        if (!TryComp<MeleeWeaponComponent>(attacker, out var meleeWeapon)
            || !_actionBlocker.CanAttack(attacker, target, (attacker, meleeWeapon)))
            return;

        var damage = new DamageSpecifier();
        damage.DamageDict.Add("Slash", 8);
        _damageable.TryChangeDamage(target, damage, out var damageResult, origin: attacker);

        var damageSound = SharedMeleeWeaponSystem.GetHighestDamageSound(damage, _prototypes);
        _meleeSound.PlayHitSound(target, attacker, damageSound, null, meleeWeapon);

        if (damageResult.GetTotal() <= FixedPoint2.Zero || TerminatingOrDeleted(target))
            return;

        var targetXform = Transform(target);
        var predictedUser = EntityManager.GetPredictedAudioUser(attacker);
        var filter = Filter.Pvs(targetXform.Coordinates, entityMan: EntityManager)
            .RemoveWhereAttachedEntity(o => o == attacker || o == predictedUser);
        _colorFlash.RaiseEffect(Color.Red, new List<EntityUid> { target }, filter);
    }

    private void KnockdownPouncer(EntityUid uid, FelionoidPounceComponent comp)
        => _stun.TryKnockdown(uid, TimeSpan.FromSeconds(comp.KnockdownDuration), force: true);

    private bool TryPounce(EntityUid uid, FelionoidPounceComponent comp, MapCoordinates targetCoords)
    {
        if (!TryGetPounceDirection(uid, comp, targetCoords, out var direction))
            return false;

        comp.Pouncing = true;
        comp.PounceEndTime = _timing.CurTime + _pounceTimeout;
        Dirty(uid, comp);
        if (!_throwing.TryThrow(
                uid,
                direction,
                baseThrowSpeed: comp.JumpSpeed,
                compensateFriction: true,
                doSpin: false,
                predicted: true))
        {
            comp.Pouncing = false;
            comp.PounceEndTime = TimeSpan.Zero;
            Dirty(uid, comp);
            return false;
        }

        _chat.TryEmoteWithoutChat(uid, "Meow");
        _stamina.TakeStaminaDamage(uid, comp.StaminaCost, visual: false);
        return true;
    }

    private bool TryGetPounceDirection(
        EntityUid uid,
        FelionoidPounceComponent comp,
        MapCoordinates targetCoords,
        out Vector2 direction)
    {
        var performerCoords = _transform.GetMapCoordinates(uid);
        if (performerCoords.MapId != targetCoords.MapId)
        {
            direction = default;
            return false;
        }

        direction = targetCoords.Position - performerCoords.Position;
        var distanceSquared = direction.LengthSquared();
        if (distanceSquared <= 0.0001f || comp.JumpDistance <= 0 || comp.JumpSpeed <= 0)
            return false;

        if (distanceSquared > comp.JumpDistance * comp.JumpDistance)
            direction = Vector2.Normalize(direction) * comp.JumpDistance;

        return true;
    }

    private void RefundPounce(FelionoidPounceComponent comp)
    {
        if (comp.ActionEntity is not { } actionEntity)
            return;

        _charges.AddCharges((actionEntity, null, null), 1);
        _action.ClearCooldown(actionEntity);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<FelionoidPounceComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.PounceStopThrowPending)
            {
                var target = comp.PouncePendingHitTarget;
                comp.PounceStopThrowPending = false;
                comp.PouncePendingHitTarget = null;
                Dirty(uid, comp);
                if (TryComp<ThrownItemComponent>(uid, out var thrown))
                    _thrown.StopThrow(uid, thrown);
                if (target is { } hitTarget)
                    ResolvePounceHit(uid, comp, hitTarget);
            }

            if (!comp.Pouncing || now < comp.PounceEndTime)
                continue;

            comp.Pouncing = false;
            comp.PounceEndTime = TimeSpan.Zero;
            Dirty(uid, comp);
        }
    }
}
