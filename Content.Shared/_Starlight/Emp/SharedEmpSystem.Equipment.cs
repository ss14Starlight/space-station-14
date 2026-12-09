using Content.Shared._Starlight.Emp;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Power.Components;
using Content.Shared.PowerCell;
using Robust.Shared.Containers;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Emp;

public abstract partial class SharedEmpSystem
{
    [Dependency] private SharedContainerSystem _empContainers = default!;
    [Dependency] private PowerCellSystem _empPowerCells = default!;
    [Dependency] private ItemToggleSystem _empItemToggle = default!;

    private void InitializeEquipment()
    {
        SubscribeLocalEvent<EmpImmuneComponent, EmpAttemptEvent>(OnEmpImmuneAttempt);
        SubscribeLocalEvent<BatteryComponent, EmpAttemptEvent>(OnSlottedCellEmpAttempt);
        SubscribeLocalEvent<EmpDisruptibleToggleComponent, EmpPulseEvent>(OnToggleEmpPulse);
        SubscribeLocalEvent<EmpDisruptibleToggleComponent, ItemToggleActivateAttemptEvent>(OnDisruptedToggleAttempt);
    }

    private void OnEmpImmuneAttempt(Entity<EmpImmuneComponent> ent, ref EmpAttemptEvent args)
        => args.Cancelled = true;

    private void OnSlottedCellEmpAttempt(Entity<BatteryComponent> ent, ref EmpAttemptEvent args)
    {
        if (!_empContainers.TryGetContainingContainer(ent.Owner, out var container) ||
            !_resistanceQuery.TryComp(container.Owner, out var resistance) ||
            resistance.BatteryDrainThresholds.Count == 0 ||
            !_empPowerCells.TryGetBatteryFromSlot(container.Owner, out var cell) ||
            cell?.Owner != ent.Owner)
        {
            return;
        }

        // The chassis' drain thresholds protect its power cell, but not its modules' equipment. While we could probably fix this, I think it's fine...
        OnResistEmpAttempt((container.Owner, resistance), ref args);
    }

    private void OnToggleEmpPulse(Entity<EmpDisruptibleToggleComponent> ent, ref EmpPulseEvent args)
    {
        args.Affected = true;
        args.Disabled = true;
        args.Duration = ent.Comp.DisableDuration;
        _empItemToggle.TryDeactivate(ent.Owner, args.User, showPopup: false);
    }

    private void OnDisruptedToggleAttempt(Entity<EmpDisruptibleToggleComponent> ent, ref ItemToggleActivateAttemptEvent args)
    {
        if (!HasComp<EmpDisabledComponent>(ent))
            return;

        args.Cancelled = true;
        args.Popup = Loc.GetString("emp-disrupted-item-activate");
    }
}
