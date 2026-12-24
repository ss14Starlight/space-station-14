using Content.Shared._Starlight.Mechs.Components;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Verbs;
using Content.Shared.Whitelist;
using Robust.Shared.Containers;

namespace Content.Shared._Starlight.Mechs.Systems;

public abstract partial class SharedMechSystem
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    [SubscribeLocalEvent]
    private void OnEquipmentInsertAttempt(Entity<MechComponent> ent, ref ContainerIsInsertingAttemptEvent args)
    {
        if (args.Container.ID != ent.Comp.EquipmentContainerId || args.Cancelled)
            return;

        if (!CanInstallEquipment(ent, args.EntityUid))
            args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnEquipmentInserted(Entity<MechComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.EquipmentContainerId ||
            !TryComp<MechEquipmentComponent>(args.Entity, out var equipment))
            return;

        equipment.Mech = ent.Owner;
        Dirty(args.Entity, equipment);

        if (ent.Comp.SelectedEquipment == null && equipment.Selectable)
        {
            ent.Comp.SelectedEquipment = args.Entity;
            DirtyField(ent, ent.Comp, nameof(MechComponent.SelectedEquipment));
        }

        var ev = new MechEquipmentInstalledEvent(ent.Owner);
        RaiseLocalEvent(args.Entity, ref ev);
    }

    [SubscribeLocalEvent]
    private void OnEquipmentRemoved(Entity<MechComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.EquipmentContainerId)
            return;

        if (ent.Comp.SelectedEquipment == args.Entity)
        {
            ent.Comp.SelectedEquipment = null;
            DirtyField(ent, ent.Comp, nameof(MechComponent.SelectedEquipment));
        }

        if (!TryComp<MechEquipmentComponent>(args.Entity, out var equipment))
            return;

        equipment.Mech = null;
        Dirty(args.Entity, equipment);

        var ev = new MechEquipmentRemovedEvent(ent.Owner);
        RaiseLocalEvent(args.Entity, ref ev);
    }

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<MechComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<MechEquipmentComponent>(args.Used, out var equipment) || equipment.Mech != null)
            return;

        args.Handled = true;

        if (Vehicle.HasOperator(ent.Owner))
        {
            _popup.PopupClient(Loc.GetString("mech-popup-occupied"), ent.Owner, args.User);
            return;
        }

        if (!CanInstallEquipment(ent, args.Used, args.User))
            return;

        var doAfter = new DoAfterArgs(EntityManager, args.User, equipment.InstallDelay, new MechInstallEquipmentDoAfterEvent(), ent.Owner, target: ent.Owner, used: args.Used)
        {
            BreakOnMove = true,
            NeedHand = true,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<MechComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null || Vehicle.HasOperator(ent.Owner))
            return;

        var user = args.User;
        foreach (var equipment in ent.Comp.EquipmentContainer.ContainedEntities)
        {
            if (!TryComp<MechEquipmentComponent>(equipment, out var equipmentComp))
                continue;

            var target = equipment;
            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString("mech-verb-remove-equipment", ("equipment", equipment)),
                Category = VerbCategory.Eject,
                Act = () =>
                {
                    var doAfter = new DoAfterArgs(EntityManager, user, equipmentComp.InstallDelay, new MechRemoveEquipmentDoAfterEvent(), ent.Owner, target: ent.Owner, used: target)
                    {
                        BreakOnMove = true,
                        NeedHand = true,
                    };
                    _doAfter.TryStartDoAfter(doAfter);
                },
            });
        }
    }

    [SubscribeLocalEvent]
    private void OnInstallDoAfter(Entity<MechComponent> ent, ref MechInstallEquipmentDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Used is not { } used || Vehicle.HasOperator(ent.Owner))
            return;

        if (!TryInsertEquipment(ent, used, args.User))
            return;

        args.Handled = true;
        _popup.PopupClient(Loc.GetString("mech-popup-equipment-installed", ("equipment", used), ("mech", ent.Owner)), ent.Owner, args.User);
    }

    [SubscribeLocalEvent]
    private void OnRemoveDoAfter(Entity<MechComponent> ent, ref MechRemoveEquipmentDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Used is not { } used || Vehicle.HasOperator(ent.Owner) ||
            !ent.Comp.EquipmentContainer.Contains(used))
            return;

        if (!_container.Remove(used, ent.Comp.EquipmentContainer))
            return;

        args.Handled = true;
        _hands.PickupOrDrop(args.User, used);
    }

    /// <summary>
    /// Checks if the equipment fits the mech. Popups go to the user, if given.
    /// </summary>
    public bool CanInstallEquipment(Entity<MechComponent> ent, EntityUid equipment, EntityUid? user = null)
    {
        if (!TryComp<MechEquipmentComponent>(equipment, out var equipmentComp))
            return false;

        if (_whitelist.IsWhitelistFail(equipmentComp.MechWhitelist, ent.Owner))
        {
            if (user != null)
                _popup.PopupClient(Loc.GetString("mech-popup-equipment-incompatible", ("equipment", equipment)), ent.Owner, user.Value);
            return false;
        }

        if (ent.Comp.EquipmentContainer.Count >= ent.Comp.MaxEquipment)
        {
            if (user != null)
                _popup.PopupClient(Loc.GetString("mech-popup-equipment-full"), ent.Owner, user.Value);
            return false;
        }

        return true;
    }

    public bool TryInsertEquipment(Entity<MechComponent> ent, EntityUid equipment, EntityUid? user = null)
    {
        if (!CanInstallEquipment(ent, equipment, user))
            return false;

        return _container.Insert(equipment, ent.Comp.EquipmentContainer);
    }
}
