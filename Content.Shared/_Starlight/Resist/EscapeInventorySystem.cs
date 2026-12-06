using System.Diagnostics.CodeAnalysis;
using Content.Shared.Storage.Components;
using Content.Shared.ActionBlocker;
using Content.Shared.Alert;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Content.Shared.Resist;
using Content.Shared.Storage;
using Content.Shared.Vehicle.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Containers;
using Robust.Shared.Network;

namespace Content.Shared._Starlight.Resist;

public sealed partial class EscapeInventorySystem : EntitySystem
{
    [Dependency] private SharedDoAfterSystem _doAfterSystem = null!;
    [Dependency] private SharedPopupSystem _popupSystem = null!;
    [Dependency] private SharedContainerSystem _containerSystem = null!;
    [Dependency] private ActionBlockerSystem _actionBlockerSystem = null!;
    [Dependency] private VehicleSystem _vehicles = null!;
    [Dependency] private SharedHandsSystem _handsSystem = null!;
    [Dependency] private EscapeContainerSystem _escapeContainer = null!;
    [Dependency] private SharedTransformSystem _transformSystem = null!;
    [Dependency] private AlertsSystem _alert = null!;
    [Dependency] private INetManager _net = null!;

    private static readonly ProtoId<AlertPrototype> _escapingAlertPrototype = "Escaping";

    [SubscribeLocalEvent]
    private void OnRelayMovement(Entity<CanEscapeInventoryComponent> ent, ref MoveInputEvent args)
    {
        if (!args.HasDirectionalMovement)
            return;

        if (!_containerSystem.TryGetContainingContainer((ent, null, null), out var container) ||
            !_actionBlockerSystem.CanInteract(ent, container.Owner))
            return;

        if (_vehicles.GetRideVehicle(ent) == container.Owner)
            return;

        // Make sure there's nothing stopped the removal (like being glued)
        if (!_containerSystem.CanRemove(ent, container))
        {
            _popupSystem.PopupClient(Loc.GetString("escape-inventory-component-failed-resisting"), ent, ent);
            return;
        }

        // Contested
        if (_handsSystem.IsHolding(container.Owner, ent, out _))
        {
            AttemptEscape(ent, container.Owner, ent.Comp.BaseResistTime);
            return;
        }

        // Uncontested
        if (HasComp<StorageComponent>(container.Owner) || HasComp<InventoryComponent>(container.Owner) ||
            HasComp<SecretStashComponent>(container.Owner))
        {
            AttemptEscape(ent, container.Owner);
            return;
        }

        // Uncontested - Escape from borg modules and such
        if (_escapeContainer.IsPersonnelStorage(container)) AttemptEscape(ent, container.Owner);
    }

    private void AttemptEscape(Entity<CanEscapeInventoryComponent> ent, EntityUid container, float multiplier = 1)
    {
        if (TryGetEscapeDoAfter(ent, out _))
            return;

        var doAfterEventArgs =
            new DoAfterArgs(EntityManager, ent, multiplier * ent.Comp.ResistMultiplier,
                new EscapeInventoryEvent(), ent, target: container)
            {
                BreakOnMove = true, BreakOnDamage = true, NeedHand = false
            };

        if (!_doAfterSystem.TryStartDoAfter(doAfterEventArgs))
            return;

        _alert.ShowAlert(ent.Owner, _escapingAlertPrototype);

        _popupSystem.PopupClient(Loc.GetString("escape-inventory-component-start-resisting"), ent, ent);

        if (_net.IsServer)
            _popupSystem.PopupEntity(Loc.GetString("escape-inventory-component-start-resisting-target"), container,
                container);
    }

    [SubscribeLocalEvent]
    private void OnEscape(Entity<CanEscapeInventoryComponent> ent, ref EscapeInventoryEvent args)
    {
        _alert.ClearAlert(ent.Owner, _escapingAlertPrototype);

        if (args.Handled || args.Cancelled)
            return;

        if (_containerSystem.TryGetContainingContainer((ent, null, null), out var container) &&
            _escapeContainer.IsPersonnelStorage(container))
        {
            // Remove from the container and put on the floor
            _containerSystem.Remove((ent, Transform(ent)), container, reparent: false);
            _transformSystem.AttachToGridOrMap(ent, Transform(ent));
        }
        else
        {
            _containerSystem.AttachParentToContainerOrGrid((ent, Transform(ent)));
            DropIfTrapped(ent);
        }

        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnDropped(Entity<CanEscapeInventoryComponent> ent, ref DroppedEvent args)
    {
        if (TryGetEscapeDoAfter(ent, out var id))
            _doAfterSystem.Cancel(id);
    }

    [SubscribeLocalEvent]
    private void OnEscapeAlert(Entity<CanEscapeInventoryComponent> ent, ref EscapingInventoryAlertEvent args)
    {
        if (TryGetEscapeDoAfter(ent, out var id))
            _doAfterSystem.Cancel(id);
        _alert.ClearAlert(ent.Owner, _escapingAlertPrototype);

        if (!_containerSystem.TryGetContainingContainer(ent.Owner, out var container))
            return;

        _popupSystem.PopupClient(Loc.GetString("escape-inventory-component-stop-resisting"), ent, ent);

        if (_net.IsServer)
            _popupSystem.PopupEntity(Loc.GetString("escape-inventory-component-stop-resisting-target"),
                container.Owner, container.Owner);

        args.Handled = true;
    }

    private void DropIfTrapped(EntityUid uid)
    {
        if (!_containerSystem.TryGetContainingContainer((uid, null, null), out var container)
            || !_escapeContainer.IsTrappedAfterEscape(uid, container))
            return;

        if (!_containerSystem.Remove((uid, Transform(uid)), container, reparent: false))
            return;

        _transformSystem.AttachToGridOrMap(uid, Transform(uid));
    }

    private bool TryGetEscapeDoAfter(EntityUid uid, [NotNullWhen(true)] out DoAfterId? id)
    {
        id = null;
        if (!TryComp<DoAfterComponent>(uid, out var comp))
            return false;

        foreach (var doAfter in comp.DoAfters.Values)
        {
            if (doAfter.Cancelled || doAfter.Completed || doAfter.Args.Event is not EscapeInventoryEvent)
                continue;

            id = doAfter.Id;
            return true;
        }

        return false;
    }
}
