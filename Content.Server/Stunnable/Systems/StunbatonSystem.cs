using Content.Server.Power.Components;
using Content.Shared.PowerCell;
using Content.Server.Power.EntitySystems;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage.Events;
using Content.Shared.Examine;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Stunnable;
using Robust.Shared.Containers;
using Content.Shared._Starlight.Stunnable;

namespace Content.Server.Stunnable.Systems
{
    public sealed partial class StunbatonSystem : SharedStunbatonSystem
    {
        [Dependency] private RiggableSystem _riggableSystem = default!;
        [Dependency] private SharedPopupSystem _popup = default!;
        [Dependency] private SharedBatterySystem _battery = default!;
        [Dependency] private ItemToggleSystem _itemToggle = default!;
        #region Starlight
        [Dependency] private PowerCellSystem _powerCell = default!;
        [Dependency] private SharedAppearanceSystem _appearance = default!;
        #endregion

        public override void Initialize()
        {
            base.Initialize();

            SubscribeLocalEvent<StunbatonComponent, ExaminedEvent>(OnExamined);
            SubscribeLocalEvent<StunbatonComponent, SolutionChangedEvent>(OnSolutionChange);
            SubscribeLocalEvent<StunbatonComponent, StaminaDamageOnHitAttemptEvent>(OnStaminaHitAttempt);
            SubscribeLocalEvent<StunbatonComponent, ChargeChangedEvent>(OnChargeChanged);
            SubscribeLocalEvent<StunbatonComponent, EntInsertedIntoContainerMessage>(OnCellSlotInserted); // Starlight-edit
            SubscribeLocalEvent<StunbatonComponent, EntRemovedFromContainerMessage>(OnCellSlotRemoved); // Starlight-edit
        }

        private void OnStaminaHitAttempt(Entity<StunbatonComponent> entity, ref StaminaDamageOnHitAttemptEvent args)
        {
            // 🌟Starlight🌟 start
            // Stunbatons check for power cells if they have no BatteryComponent
            Entity<BatteryComponent>? batteryEntity = null;
            if (!_itemToggle.IsActivated(entity.Owner) ||
            !(TryComp(entity.Owner, out BatteryComponent? battery) ||
            _powerCell.TryGetBatteryFromSlot(entity.Owner, out batteryEntity)) ||
            !_battery.TryUseCharge(batteryEntity.HasValue ? batteryEntity.Value.AsNullable() : (entity.Owner, battery), entity.Comp.EnergyPerUse))
            {
                args.Cancelled = true;
            }
            // 🌟Starlight🌟 end
        }

        private void OnExamined(Entity<StunbatonComponent> entity, ref ExaminedEvent args)
        {
            var onMsg = _itemToggle.IsActivated(entity.Owner)
            ? Loc.GetString("comp-stunbaton-examined-on")
            : Loc.GetString("comp-stunbaton-examined-off");
            args.PushMarkup(onMsg);

            // 🌟Starlight🌟 start
            Entity<BatteryComponent>? batteryEnt = null;
            if (TryComp<BatteryComponent>(entity.Owner, out var battery) ||
                _powerCell.TryGetBatteryFromSlot(entity.Owner, out batteryEnt))
            {
                if (batteryEnt.HasValue)
                {
                    battery = batteryEnt.Value;
                }

                if(battery == null)
                    return;

                var count = (int)(_battery.GetCharge(battery.Owner) / entity.Comp.EnergyPerUse);
                args.PushMarkup(Loc.GetString("melee-battery-examine", ("color", "yellow"), ("count", count)));
            }

            // 🌟Starlight🌟 end
        }

        protected override void TryTurnOn(Entity<StunbatonComponent> entity, ref ItemToggleActivateAttemptEvent args)
        {
            base.TryTurnOn(entity, ref args);

            // 🌟Starlight🌟 start
            Entity<BatteryComponent>? batteryEnt = null;
            if (TryComp<BatteryComponent>(entity.Owner, out var battery) ||
                _powerCell.TryGetBatteryFromSlot(entity.Owner, out batteryEnt))
            {
                if (batteryEnt.HasValue)
                {
                    battery = batteryEnt.Value;
                    if(battery == null)
                        return;

                    if (_battery.GetCharge(battery.Owner) < entity.Comp.EnergyPerUse)
                    {
                        args.Cancelled = true;
                        if (args.User != null)
                        {
                            _popup.PopupEntity(Loc.GetString("stunbaton-component-low-charge"), (EntityUid)args.User, (EntityUid)args.User);
                        }
                        return;
                    }

                    if (TryComp<RiggableComponent>(battery.Owner, out var rig) && rig.IsRigged)
                    {
                        _riggableSystem.Explode(entity.Owner, _battery.GetCharge(battery.Owner), args.User);
                    }
                    UpdateAppearance(entity, isActive: true);
                }
            }
            // 🌟Starlight🌟 end
        }

        // https://github.com/space-wizards/space-station-14/pull/17288#discussion_r1241213341
        private void OnSolutionChange(Entity<StunbatonComponent> entity, ref SolutionChangedEvent args)
        {
            // Explode if baton is activated and rigged.
            if (!TryComp<RiggableComponent>(entity, out var riggable) ||
                !TryComp<BatteryComponent>(entity, out var battery))
                return;

            if (_itemToggle.IsActivated(entity.Owner) && riggable.IsRigged)
                _riggableSystem.Explode(entity.Owner, _battery.GetCharge((entity, battery)));
        }

        #region Starlight
        protected override void TryTurnOff(Entity<StunbatonComponent> ent, ref ItemToggleDeactivateAttemptEvent args)
        {
            base.TryTurnOff(ent, ref args);
            if(args.Cancelled)
                return;
            UpdateAppearance(ent, isActive: false);
        }
        private void OnChargeChanged(Entity<StunbatonComponent> entity, ref ChargeChangedEvent args)
        {
            // 🌟Starlight🌟 start
            Entity<BatteryComponent>? batteryEnt = null;
            if (TryComp<BatteryComponent>(entity.Owner, out var battery) ||
                _powerCell.TryGetBatteryFromSlot(entity.Owner, out batteryEnt))
            {
                if(batteryEnt.HasValue)
                    battery = batteryEnt.Value;
                if (battery != null)
                {
                    if (battery.LastCharge < entity.Comp.EnergyPerUse)
                    {
                        _itemToggle.TryDeactivate(entity.Owner, predicted: false);
                        UpdateAppearance(entity, isActive: false);
                    }
                }
            }
            // 🌟Starlight🌟 end
        }

        private void OnCellSlotInserted(Entity<StunbatonComponent> ent, ref EntInsertedIntoContainerMessage args)
        {
            UpdateAppearance(ent);
        }
        private void OnCellSlotRemoved(Entity<StunbatonComponent> ent, ref EntRemovedFromContainerMessage args)
        {
            UpdateAppearance(ent);
        }

        private void UpdateAppearance(EntityUid uid, StunbatonComponent? comp = null, AppearanceComponent? appearance = null, bool isActive = false)
        {
            if (!Resolve(uid, ref comp, ref appearance, false))
                return;

            Entity<BatteryComponent>? batteryEnt = null;
            if (TryComp<BatteryComponent>(uid, out var battery) ||
                _powerCell.TryGetBatteryFromSlot(uid, out batteryEnt))
            {
                _appearance.SetData(uid, StunbatonVisuals.Stunbaton_on, isActive);
                _appearance.SetData(uid, StunbatonVisuals.Stunbaton_off, !isActive);
                _appearance.SetData(uid, StunbatonVisuals.Stunbaton_nocell, false);
            }
            else
            {
                _appearance.SetData(uid, StunbatonVisuals.Stunbaton_on, false);
                _appearance.SetData(uid, StunbatonVisuals.Stunbaton_off, false);
                _appearance.SetData(uid, StunbatonVisuals.Stunbaton_nocell, true);
            }
        }
        #endregion
    }
}
