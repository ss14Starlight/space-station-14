using Content.Shared._Starlight.Mechs.Components;
using Content.Shared._Starlight.Weapons.Melee.Events;
using Content.Shared.CombatMode;
using Content.Shared.Interaction.Events;
using Content.Shared.MouseRotator;
using Content.Shared.Movement.Components;
using Content.Shared.Power;
using Content.Shared.PowerCell;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Events;

namespace Content.Shared._Starlight.Mechs.Systems;

public abstract partial class SharedMechSystem
{
    [Dependency] private SharedCombatModeSystem _combatMode = default!;

    private void InitializeCombat()
    {
        SubscribeLocalEvent<MechComponent, ChargeChangedEvent>(RelayToPoweredEquipment);
        SubscribeLocalEvent<MechPoweredEquipmentComponent, GetChargeEvent>(RelayToMech);
        SubscribeLocalEvent<MechPoweredEquipmentComponent, ChangeChargeEvent>(RelayToMech);
        SubscribeLocalEvent<MechPoweredEquipmentComponent, MechEquipmentInstalledEvent>(OnPoweredEquipmentChanged);
        SubscribeLocalEvent<MechPoweredEquipmentComponent, MechEquipmentRemovedEvent>(OnPoweredEquipmentChanged);
    }

    [SubscribeLocalEvent]
    private void OnPilotGetMeleeWeapon(Entity<MechPilotComponent> ent, ref GetMeleeWeaponEvent args)
    {
        if (args.Handled || !TryComp<MechComponent>(ent.Comp.Mech, out var mech))
            return;

        args.Weapon = GetSelectedEquipment((ent.Comp.Mech, mech)) ?? ent.Comp.Mech;
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnPilotGetMeleeOrigin(Entity<MechPilotComponent> ent, ref GetMeleeOriginEvent args)
    {
        if (args.Handled)
            return;

        args.OriginEntity = ent.Comp.Mech;
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnPilotAttackAttempt(Entity<MechPilotComponent> ent, ref AttackAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (args.Disarm || !TryComp<MechComponent>(ent.Comp.Mech, out var mech) || !mech.Powered)
            args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnEquipmentShotAttempted(Entity<MechEquipmentComponent> ent, ref ShotAttemptedEvent args)
    {
        if (args.Cancelled)
            return;

        if (!TryComp<MechComponent>(ent.Comp.Mech, out var mech) || !mech.Powered)
            args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnPilotShotAttempted(Entity<MechPilotComponent> ent, ref ShotAttemptedEvent args)
    {
        if (!TryComp<MechEquipmentComponent>(args.Used, out var equipment) || equipment.Mech != ent.Comp.Mech)
            args.Cancel();
    }

    private void RelayToPoweredEquipment<T>(Entity<MechComponent> ent, ref T args) where T : notnull
    {
        foreach (var equipment in ent.Comp.EquipmentContainer.ContainedEntities)
        {
            if (HasComp<MechPoweredEquipmentComponent>(equipment))
                RaiseLocalEvent(equipment, ref args);
        }
    }

    private void RelayToMech<T>(Entity<MechPoweredEquipmentComponent> ent, ref T args) where T : notnull
    {
        if (TryComp<MechEquipmentComponent>(ent, out var equipment) && equipment.Mech is { } mech)
            RaiseLocalEvent(mech, ref args);
    }

    private void OnPoweredEquipmentChanged<T>(Entity<MechPoweredEquipmentComponent> ent, ref T args) where T : notnull
    {
        var ev = new PowerCellChangedEvent(false);
        RaiseLocalEvent(ent, ref ev);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<MechComponent>();
        while (query.MoveNext(out var uid, out var mech))
        {
            UpdateCombatFacing((uid, mech));
        }
    }

    /// <summary>
    /// Rotates mech to pilot's combat cursor while in... combat.
    /// </summary>
    private void UpdateCombatFacing(Entity<MechComponent> ent)
    {
        var facing = ent.Comp.Powered &&
                    Vehicle.GetOperatorOrNull(ent.Owner) is { } pilot &&
                    _combatMode.IsInCombatMode(pilot);

        if (facing == HasComp<MouseRotatorComponent>(ent))
            return;

        if (facing)
        {
            EnsureComp<MouseRotatorComponent>(ent);
            EnsureComp<NoRotateOnMoveComponent>(ent);
        }
        else
        {
            RemComp<MouseRotatorComponent>(ent);
            RemComp<NoRotateOnMoveComponent>(ent);
        }
    }
}
