using System.Linq;
using Content.Shared._Starlight.Mechs.Components;
using Content.Shared.Actions;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.PowerCell.Components;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Vehicle;
using Content.Shared.Vehicle.Systems;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._Starlight.Mechs.Systems;

public abstract partial class SharedMechSystem : EntitySystem
{
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] protected INetManager Net = default!;
    [Dependency] protected PowerCellSystem PowerCell = default!;
    [Dependency] protected SharedBatterySystem Battery = default!;
    [Dependency] protected VehicleSystem Vehicle = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedGunSystem _guns = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedBorgSystem _borg = default!;

    public override void Initialize()
        => InitializeCombat();

    [SubscribeLocalEvent]
    private void OnInit(Entity<MechComponent> ent, ref ComponentInit args)
        => ent.Comp.EquipmentContainer = _container.EnsureContainer<Container>(ent, ent.Comp.EquipmentContainerId);

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<MechComponent> ent, ref MapInitEvent args)
    {
        foreach (var proto in ent.Comp.StartingEquipment)
        {
            var equipment = SpawnAtPosition(proto, Transform(ent).Coordinates);
            if (!TryInsertEquipment(ent, equipment))
                Del(equipment);
        }

        UpdatePowered(ent, false);
    }

    [SubscribeLocalEvent]
    private void OnOperatorSet(Entity<MechComponent> ent, ref VehicleOperatorSetEvent args)
    {
        if (args.OldOperator is { } oldPilot)
        {
            if (TryComp<BorgChassisComponent>(oldPilot, out var oldBorg))
                _borg.RestoreModuleSelectionAfterMech((oldPilot, oldBorg));

            RemCompDeferred<MechPilotComponent>(oldPilot);
            if (Net.IsServer)
                _actions.RemoveProvidedActions(oldPilot, ent.Owner);
        }

        if (args.NewOperator is { } pilot)
        {
            if (TryComp<BorgChassisComponent>(pilot, out var borg))
            {
                _borg.StoreModuleSelectionBeforeMech((pilot, borg));
                _borg.UnselectModule((pilot, borg));
            }

            _interaction.SetRelay(pilot, ent.Owner, EnsureComp<InteractionRelayComponent>(pilot));

            var pilotComp = EnsureComp<MechPilotComponent>(pilot);
            pilotComp.Mech = ent.Owner;
            Dirty(pilot, pilotComp);

            _guns.CancelBursts(pilot);

            if (Net.IsServer)
            {
                _actions.AddAction(pilot, ref ent.Comp.CycleEquipmentActionEntity, ent.Comp.CycleEquipmentAction, ent.Owner);
                _actions.AddAction(pilot, ref ent.Comp.EjectActionEntity, ent.Comp.EjectAction, ent.Owner);
                Dirty(ent);

                _audio.PlayEntity(ent.Comp.Powered ? ent.Comp.NominalSound : ent.Comp.LowPowerSound, pilot, ent.Owner);
            }
        }

        SetCellLocked(ent, args.NewOperator != null);
        PowerCell.SetDrawEnabled(ent.Owner, args.NewOperator != null);
    }

    [SubscribeLocalEvent]
    private void OnCanRun(Entity<MechComponent> ent, ref VehicleCanRunEvent args)
    {
        if (!ent.Comp.Powered)
            args.CanRun = false;
    }

    [SubscribeLocalEvent]
    private void OnExitAttempt(Entity<MechComponent> ent, ref ContainerVehicleExitAttemptEvent args)
    {
        if (Vehicle.GetOperatorOrNull(ent.Owner) is not { } pilot ||
            args.User == pilot ||
            !_mobState.IsIncapacitated(pilot))
        {
            args.Cancelled = true;
        }
    }

    [SubscribeLocalEvent]
    private void OnGetUsedEntity(Entity<MechComponent> ent, ref GetUsedEntityEvent args)
    {
        if (args.Handled)
            return;

        if (GetSelectedEquipment(ent) is { } selected)
            args.Used = selected;
    }

    [SubscribeLocalEvent]
    private void OnInteractionAttempt(Entity<MechComponent> ent, ref InteractionAttemptEvent args)
    {
        if (!ent.Comp.Powered || GetSelectedEquipment(ent) == null || !Vehicle.HasOperator(ent.Owner))
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnCycleEquipment(Entity<MechComponent> ent, ref MechCycleEquipmentActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        CycleEquipment(ent, args.Performer);
    }

    [SubscribeLocalEvent]
    private void OnEjectAction(Entity<MechComponent> ent, ref MechEjectActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var doAfter = new DoAfterArgs(EntityManager, args.Performer, ent.Comp.EjectDelay, new MechEjectDoAfterEvent(), ent.Owner, target: ent.Owner)
        {
            BreakOnDamage = false,
            NeedHand = false,
            RequireCanInteract = false,
        };

        if (_doAfter.TryStartDoAfter(doAfter))
            _popup.PopupClient(Loc.GetString("mech-popup-ejecting"), ent.Owner, args.Performer);
    }

    [SubscribeLocalEvent]
    private void OnEjectDoAfter(Entity<MechComponent> ent, ref MechEjectDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        if (Vehicle.GetOperatorOrNull(ent.Owner) != args.User)
            return;

        args.Handled = Vehicle.TryExit(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnPowerCellChanged(Entity<MechComponent> ent, ref PowerCellChangedEvent args)
    {
        UpdatePowered(ent);
        RelayToPoweredEquipment(ent, ref args);
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<MechComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        using (args.PushGroup(nameof(MechComponent)))
        {
            if (GetIntegrity(ent.Owner) is { } integrity)
                args.PushMarkup(Loc.GetString("mech-examine-integrity", ("percent", (int) MathF.Round(integrity * 100f))));

            if (GetChargeLevel(ent.Owner) is { } charge)
                args.PushMarkup(Loc.GetString("mech-examine-charge", ("percent", (int) MathF.Round(charge * 100f))));
            else
                args.PushMarkup(Loc.GetString("mech-examine-no-cell"));

            if (ent.Comp.EquipmentContainer.ContainedEntities.Count == 0)
                return;

            args.PushMarkup(Loc.GetString("mech-examine-equipment-header"));
            foreach (var equipment in ent.Comp.EquipmentContainer.ContainedEntities)
            {
                args.PushMarkup(Loc.GetString("mech-examine-equipment-entry", ("equipment", equipment)));
            }
        }
    }

    /// <summary>
    /// Selects the next selectable equipment, wrapping around to nothing.
    /// </summary>
    public void CycleEquipment(Entity<MechComponent> ent, EntityUid? user = null)
    {
        var selectable = ent.Comp.EquipmentContainer.ContainedEntities
            .Where(e => TryComp<MechEquipmentComponent>(e, out var equipment) && equipment.Selectable)
            .ToList();

        EntityUid? next = null;
        if (selectable.Count > 0)
        {
            var index = ent.Comp.SelectedEquipment is { } current ? selectable.IndexOf(current) : -1;
            next = index + 1 < selectable.Count ? selectable[index + 1] : null;
        }

        ent.Comp.SelectedEquipment = next;
        DirtyField(ent, ent.Comp, nameof(MechComponent.SelectedEquipment));

        if (user == null)
            return;

        var message = next is { } selected
            ? Loc.GetString("mech-popup-equipment-selected", ("equipment", selected))
            : Loc.GetString("mech-popup-equipment-none");
        _popup.PopupClient(message, ent.Owner, user.Value);
        _audio.PlayLocal(ent.Comp.EquipmentSelectSound, ent.Owner, user.Value);
    }

    public static EntityUid? GetSelectedEquipment(Entity<MechComponent> ent)
    {
        if (ent.Comp.SelectedEquipment is not { } selected ||
            !ent.Comp.EquipmentContainer.Contains(selected))
            return null;

        return selected;
    }

    /// <summary>
    /// Uses charge from the mech's power cell.
    /// </summary>
    public bool TryUseCharge(EntityUid mech, float charge)
    {
        if (charge <= 0f)
            return true;

        var pilot = Vehicle.GetOperatorOrNull(mech);
        if (!PowerCell.TryUseCharge(mech, charge, pilot, predicted: true))
            return false;

        if (TryComp<MechComponent>(mech, out var comp))
            UpdatePowered((mech, comp));
        return true;
    }

    /// <summary>
    /// Returns the cell charge from 0 to 1, or null if there is no cell.
    /// </summary>
    public float? GetChargeLevel(EntityUid mech)
    {
        if (!PowerCell.TryGetBatteryFromSlot(mech, out var battery))
            return null;

        return Battery.GetChargeLevel(battery.Value.AsNullable());
    }

    /// <summary>
    /// Returns the remaining integrity from 0 to 1, relative to <see cref="MechComponent.MaxIntegrity"/>.
    /// </summary>
    public float? GetIntegrity(EntityUid mech)
    {
        if (!TryComp<DamageableComponent>(mech, out var damageable) ||
            !TryComp<MechComponent>(mech, out var comp) ||
            comp.MaxIntegrity <= 0f)
            return null;

        return Math.Clamp(1f - (_damageable.GetTotalDamage((mech, damageable)).Float() / comp.MaxIntegrity), 0f, 1f);
    }

    protected void UpdatePowered(Entity<MechComponent> ent, bool playSound = true)
    {
        var powered = PowerCell.HasDrawCharge(ent.Owner) && PowerCell.HasCharge(ent.Owner, 0.01f);
        if (ent.Comp.Powered == powered)
            return;

        ent.Comp.Powered = powered;
        DirtyField(ent, ent.Comp, nameof(MechComponent.Powered));
        _appearance.SetData(ent, MechVisuals.Powered, powered);
        Vehicle.RefreshCanRun(ent.Owner);

        if (!playSound || !Net.IsServer || Vehicle.GetOperatorOrNull(ent.Owner) is not { } pilot)
            return;

        _audio.PlayEntity(powered ? ent.Comp.PowerUpSound : ent.Comp.LowPowerSound, pilot, ent.Owner);
    }

    private void SetCellLocked(Entity<MechComponent> ent, bool locked)
    {
        if (!TryComp<PowerCellSlotComponent>(ent, out var cellSlot) ||
            !_itemSlots.TryGetSlot(ent, cellSlot.CellSlotId, out var slot))
            return;

        _itemSlots.SetLock(ent, slot, locked);
    }
}
