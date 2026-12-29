using Content.Shared._Starlight.Mechs.Components;
using Content.Shared._Starlight.Mechs.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.CombatMode;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Vehicle.Systems;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Timing;

namespace Content.Shared._Starlight.Mechs.Equipment;

public sealed partial class MechClampSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedCombatModeSystem _combat = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMechSystem _mech = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private VehicleSystem _vehicle = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    [SubscribeLocalEvent]
    private void OnInit(Entity<MechClampComponent> ent, ref ComponentInit args)
        => ent.Comp.Cargo = _container.EnsureContainer<Container>(ent, ent.Comp.ContainerId);

    [SubscribeLocalEvent]
    private void OnAfterInteract(Entity<MechClampComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !TryComp<MechEquipmentComponent>(ent, out var equipment) || equipment.Mech != args.User)
            return;

        var mech = args.User;
        var pilot = _vehicle.GetOperatorOrNull(mech);

        if (args.Target is not { } target || target == mech)
        {
            if (args.CanReach)
                args.Handled = TryUnload(ent, mech, args.ClickLocation);
            return;
        }

        if (!args.CanReach)
            return;

        args.Handled = true;

        if (HasComp<MobStateComponent>(target))
        {
            if (pilot != null && _combat.IsInCombatMode(pilot) && PilotCanAttack(pilot.Value, target))
                TrySqueeze(ent, mech, target, pilot.Value);
            return;
        }

        if (!CanGrab(ent, target))
        {
            if (pilot != null)
                _popup.PopupClient(Loc.GetString("mech-clamp-popup-cannot-grab", ("target", target)), mech, pilot.Value);
            return;
        }

        if (ent.Comp.Cargo.Count >= ent.Comp.MaxContents)
        {
            if (pilot != null)
                _popup.PopupClient(Loc.GetString("mech-clamp-popup-full"), mech, pilot.Value);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager, mech, ent.Comp.GrabDelay, new MechClampGrabDoAfterEvent(), ent.Owner, target: target, used: ent.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = false,
            NeedHand = false,
        };

        if (_doAfter.TryStartDoAfter(doAfter))
            _audio.PlayPredicted(ent.Comp.GrabSound, mech, pilot);
    }

    [SubscribeLocalEvent]
    private void OnGrabDoAfter(Entity<MechClampComponent> ent, ref MechClampGrabDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        if (_vehicle.GetOperatorOrNull(args.User) is not { } pilot ||
            !_actionBlocker.CanInteract(pilot, null) ||
            !CanGrab(ent, target) ||
            ent.Comp.Cargo.Count >= ent.Comp.MaxContents ||
            !_interaction.InRangeUnobstructed(args.User, target) ||
            !_mech.TryUseCharge(args.User, ent.Comp.GrabCharge))
            return;

        args.Handled = _container.Insert(target, ent.Comp.Cargo);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<MechClampComponent> ent, ref MechEquipmentRemovedEvent args)
    {
        if (_timing.ApplyingState || TerminatingOrDeleted(args.Mech) || TerminatingOrDeleted(ent))
            return;

        _container.EmptyContainer(ent.Comp.Cargo, destination: Transform(args.Mech).Coordinates);
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<MechClampComponent> ent, ref ExaminedEvent args)
        => args.PushMarkup(Loc.GetString("mech-clamp-examine-cargo", ("count", ent.Comp.Cargo.Count), ("max", ent.Comp.MaxContents)));

    private bool CanGrab(Entity<MechClampComponent> ent, EntityUid target)
    {
        if (ent.Comp.Cargo.Contains(target) || HasComp<MechComponent>(target) || HasComp<MobStateComponent>(target))
            return false;

        var xform = Transform(target);
        if (xform.Anchored || _container.IsEntityInContainer(target))
            return false;

        if (TryComp<PhysicsComponent>(target, out var physics) && physics.BodyType == BodyType.Static)
            return false;

        // Container vetoes, like an unfolded folding chair, are checked before any charge is spent.
        return !_whitelist.IsWhitelistPass(ent.Comp.Blacklist, target) && _container.CanInsert(target, ent.Comp.Cargo);
    }

    private bool TryUnload(Entity<MechClampComponent> ent, EntityUid mech, EntityCoordinates location)
    {
        if (ent.Comp.Cargo.Count == 0 || !_interaction.InRangeUnobstructed(mech, location))
            return false;

        var item = ent.Comp.Cargo.ContainedEntities[^1];
        if (!_container.Remove(item, ent.Comp.Cargo))
            return false;

        _transform.SetCoordinates(item, location);
        _transform.AttachToGridOrMap(item);
        return true;
    }

    private bool PilotCanAttack(EntityUid pilot, EntityUid target)
    {
        var ev = new AttackAttemptEvent(pilot, target);
        RaiseLocalEvent(pilot, ev);
        if (ev.Cancelled)
            return false;

        var targetEv = new GettingAttackedAttemptEvent(pilot, null, false);
        RaiseLocalEvent(target, ref targetEv);
        return !targetEv.Cancelled;
    }

    private void TrySqueeze(Entity<MechClampComponent> ent, EntityUid mech, EntityUid target, EntityUid pilot)
    {
        if (ent.Comp.SqueezeDamage == null || _timing.CurTime < ent.Comp.NextSqueeze)
            return;

        if (!_mech.TryUseCharge(mech, ent.Comp.GrabCharge))
            return;

        ent.Comp.NextSqueeze = _timing.CurTime + ent.Comp.SqueezeCooldown;
        Dirty(ent);

        _damageable.TryChangeDamage(target, ent.Comp.SqueezeDamage, origin: pilot);
        _audio.PlayPredicted(ent.Comp.SqueezeSound, target, pilot);
        _popup.PopupPredicted(Loc.GetString("mech-clamp-popup-squeeze", ("mech", mech), ("target", target)), target, pilot, PopupType.MediumCaution);
    }
}
