using Content.Shared._Starlight.Mechs.Components;
using Content.Shared._Starlight.Mechs.Systems;
using Content.Shared.CombatMode;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Vehicle.Systems;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Physics.Events;
using Robust.Shared.Timing;

namespace Content.Shared._Starlight.Mechs.Equipment;

public sealed partial class MechDrillSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedCombatModeSystem _combat = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedMechSystem _mech = default!;
    [Dependency] private VehicleSystem _vehicle = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    [SubscribeLocalEvent]
    private void OnAfterInteract(Entity<MechDrillComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled ||
            !args.CanReach ||
            args.Target is not { } target ||
            target == args.User ||
            !TryComp<MechEquipmentComponent>(ent, out var equipment) ||
            equipment.Mech != args.User ||
            !CanDrill(ent, args.User, target))
            return;

        args.Handled = true;
        TryDrill(ent, args.User, target);
    }

    [SubscribeLocalEvent]
    private void OnMechCollide(Entity<MechComponent> ent, ref StartCollideEvent args)
    {
        if (_net.IsClient || !args.OtherBody.Hard || HasComp<MobStateComponent>(args.OtherEntity))
            return;

        if (SharedMechSystem.GetSelectedEquipment(ent) is not { } selected ||
            !TryComp<MechDrillComponent>(selected, out var drill) ||
            !CanDrill((selected, drill), ent, args.OtherEntity))
            return;

        TryDrill((selected, drill), ent, args.OtherEntity, mineOnly: true);
    }

    public bool TryDrill(Entity<MechDrillComponent> ent, EntityUid mech, EntityUid target, bool mineOnly = false)
    {
        if (_timing.CurTime < ent.Comp.NextDrill)
            return false;

        var pilot = _vehicle.GetOperatorOrNull(mech);

        // No predict? (╯°□°)╯︵ ┻━┻
        if (_net.IsServer)
        {
            if (mineOnly)
            {
                var canMine = new MechDrillCanMineEvent();
                RaiseLocalEvent(target, ref canMine);
                if (!canMine.CanMine || !_mech.TryUseCharge(mech, ent.Comp.DrillCharge))
                    return false;

                var ev = new MechDrillHitEvent(mech, ent.Owner, ent.Comp.MineRadius, ent.Comp.RockDamage);
                RaiseLocalEvent(target, ref ev);
            }
            else if (!_mech.TryUseCharge(mech, ent.Comp.DrillCharge))
            {
                return false;
            }
            else
            {
                Hit(ent, mech, target, pilot);
            }
        }

        ent.Comp.NextDrill = _timing.CurTime + ent.Comp.Cooldown;
        Dirty(ent);
        // Collision drilling runs only on the server, so no client predicts the sound for the pilot.
        _audio.PlayPredicted(ent.Comp.DrillSound, mech, mineOnly ? null : pilot);
        return true;
    }

    private void Hit(Entity<MechDrillComponent> ent, EntityUid mech, EntityUid target, EntityUid? pilot)
    {
        if (HasComp<MobStateComponent>(target))
        {
            if (ent.Comp.MobDamage != null)
                _damageable.TryChangeDamage(target, ent.Comp.MobDamage, origin: pilot);
            return;
        }

        var ev = new MechDrillHitEvent(mech, ent.Owner, ent.Comp.MineRadius, ent.Comp.RockDamage);
        RaiseLocalEvent(target, ref ev);
        if (ev.Handled)
            return;

        if (ent.Comp.Damage != null)
            _damageable.TryChangeDamage(target, ent.Comp.Damage, origin: pilot);
    }

    private bool CanDrill(Entity<MechDrillComponent> ent, EntityUid mech, EntityUid target)
    {
        if (_whitelist.IsWhitelistPass(ent.Comp.Blacklist, target) || !HasComp<DamageableComponent>(target))
            return false;

        if (!HasComp<MobStateComponent>(target))
            return true;

        return ent.Comp.MobDamage != null && _combat.IsInCombatMode(_vehicle.GetOperatorOrNull(mech));
    }
}
