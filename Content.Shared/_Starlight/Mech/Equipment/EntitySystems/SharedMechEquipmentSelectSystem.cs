using Content.Shared._Starlight.Computers.RemoteControl;
using Content.Shared.Vehicle.Systems;
using Content.Shared.Popups;
using Content.Shared.Mech;
using Content.Shared.Mech.Components;
using Content.Shared.Mech.Equipment.Components;

namespace Content.Shared._Starlight.Mech.Equipment.EntitySystems;

public sealed partial class SharedMechEquipmentSelectSystem : EntitySystem
{
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private VehicleSystem _vehicle = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedRemoteControlConsoleSystem _remoteControl = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MechComponent, MechToggleEquipmentEvent>(OnSelectEquipmentAction);
        SubscribeLocalEvent<MechComponent, MechActiveEquipmentSelectMessage>(OnRadialSelected);
    }

    private void OnSelectEquipmentAction(EntityUid uid, MechComponent comp, MechToggleEquipmentEvent args)
    {
        if (args.Handled)
            return;

        if (!TryComp<UserInterfaceComponent>(uid, out var uiComp))
            return;

        args.Handled = true;

        var uiActor = args.Performer;
        if (_remoteControl.TryGetControllerForRemoteEntity(args.Performer, out var controller))
            uiActor = controller;

        var selectorOpen = _ui.IsUiOpen((uid, uiComp), MechEquipmentSelectUiKey.Key, uiActor);
        if (!selectorOpen)
            _ui.OpenUi((uid, uiComp), MechEquipmentSelectUiKey.Key, uiActor);
    }

    private void OnRadialSelected(EntityUid uid, MechComponent comp, MechActiveEquipmentSelectMessage msg)
    {
        if (_vehicle.GetOperatorOrNull(uid) is not { } pilot)
            return;

        var actorIsPilot = pilot == msg.Actor;
        var remoteController = default(EntityUid);
        var remoteControllerFound = !actorIsPilot
            && _remoteControl.TryGetControllerForRemoteEntity(pilot, out remoteController);
        var controllerMatches = actorIsPilot || (remoteControllerFound && remoteController == msg.Actor);
        if (!controllerMatches)
            return;

        var equipment = GetEntity(msg.SelectedEquipment);

        if (equipment.HasValue)
        {
            if (!TryComp<MechEquipmentComponent>(equipment.Value, out var equipComp))
                return;

            if (equipComp.EquipmentType != EquipmentType.Active)
                return;

            if (!comp.EquipmentContainer.Contains(equipment.Value))
                return;
        }

        comp.CurrentSelectedEquipment = equipment;

        var popupString = comp.CurrentSelectedEquipment != null
            ? Loc.GetString("mech-equipment-select-popup", ("item", comp.CurrentSelectedEquipment))
            : Loc.GetString("mech-equipment-select-none-popup");

        _popup.PopupPredicted(popupString, uid, msg.Actor);

        Dirty(uid, comp);
    }
}
