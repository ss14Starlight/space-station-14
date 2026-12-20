using Content.Shared.Emp;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Popups;
using Content.Shared.Tools.Systems;

namespace Content.Shared._Starlight.TacticalVisor;

/// <summary>Handles multitool pairing and orders issued through a worn visor.</summary>
public abstract partial class SharedTacticalVisorLinkSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedToolSystem _tools = default!;
    [Dependency] protected ItemToggleSystem _toggle = default!;
    [Dependency] protected SharedPopupSystem _popup = default!;
    [Dependency] protected TacticalVisorSystem _visors = default!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        Subs.BuiEvents<TacticalVisorComponent>(TacticalVisorUiKey.Roles, subs =>
        {
            subs.Event<TacticalVisorAssignRoleMessage>(OnAssignRole);
            subs.Event<TacticalVisorAssignFireteamMessage>(OnAssignFireteam);
        });
    }

    private bool TryGetWornVisor(EntityUid wearer, out Entity<TacticalVisorComponent> visor)
    {
        var slots = _inventory.GetSlotEnumerator(wearer, SlotFlags.EYES | SlotFlags.HEAD);
        while (slots.NextItem(out var item))
        {
            if (TryComp<TacticalVisorComponent>(item, out var component) && _visors.IsWornBy(item, wearer))
            {
                visor = (item, component);
                return true;
            }
        }

        visor = default;
        return false;
    }

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<InventoryComponent> target, ref InteractUsingEvent args)
    {
        if (args.Handled || args.User == target.Owner || !_tools.HasQuality(args.Used, SharedToolSystem.PulseQuality)
            || !TryGetWornVisor(target, out var peer) || !TryGetWornVisor(args.User, out var source))
            return;

        args.Handled = true;
        if (source.Comp.UsesFireteams != peer.Comp.UsesFireteams)
        {
            _popup.PopupClient(Loc.GetString("tactical-visor-link-incompatible"), target, args.User);
            return;
        }

        if (HasComp<EmpDisabledComponent>(source) || HasComp<EmpDisabledComponent>(peer))
        {
            _popup.PopupClient(Loc.GetString("tactical-visor-link-emp"), target, args.User);
            return;
        }

        var rescan = GetSquadSize(peer) > 0;
        if (rescan)
        {
            if (!CanRescan(args.User, source, peer))
                return;
        }
        else
        {
            if (source.Comp.Managed || peer.Comp.Managed)
            {
                _popup.PopupClient(Loc.GetString("tactical-visor-link-managed"), target, args.User);
                return;
            }

            var count = GetSquadSize(source);
            if (count >= TacticalVisorComponent.MaxSquadSize)
            {
                _popup.PopupClient(Loc.GetString("tactical-visor-link-full", ("max", TacticalVisorComponent.MaxSquadSize)), target, args.User);
                return;
            }

            var size = Math.Max(1, count) + 1;
            SetSquadSize(source.Owner, size);
            SetSquadSize(peer.Owner, size);
        }

        // Only the scanning player predicts the activation sound.
        var online = _toggle.TryActivate(peer.Owner, args.User, showPopup: false);
        OnPaired(source.Owner, peer.Owner, args, rescan, online);
    }

    protected virtual int GetSquadSize(Entity<TacticalVisorComponent> visor) => visor.Comp.SquadSize;

    protected abstract bool CanRescan(EntityUid user, Entity<TacticalVisorComponent> source, Entity<TacticalVisorComponent> peer);

    protected virtual void OnPaired(EntityUid source, EntityUid peer, InteractUsingEvent args, bool rescan, bool online)
    {
    }

    protected void SetSquadSize(EntityUid visor, int size)
    {
        if (TerminatingOrDeleted(visor) || !TryComp<TacticalVisorComponent>(visor, out var device)
            || device.LifeStage >= ComponentLifeStage.Stopping || device.SquadSize == size)
            return;

        device.SquadSize = size;
        Dirty(visor, device);
    }

    private void OnAssignRole(Entity<TacticalVisorComponent> ent, ref TacticalVisorAssignRoleMessage args)
        => IssueOrder(ent, args.Actor, args.Visor, args);

    private void OnAssignFireteam(Entity<TacticalVisorComponent> ent, ref TacticalVisorAssignFireteamMessage args)
        => IssueOrder(ent, args.Actor, args.Visor, args);

    private void IssueOrder(Entity<TacticalVisorComponent> visor, EntityUid user, NetEntity target, BoundUserInterfaceMessage order)
    {
        if (!_visors.IsWornBy(visor.Owner, user) || !HasComp<TacticalVisorDisplayComponent>(visor)
            || !TryComp<TacticalVisorTrackerComponent>(user, out var tracker) || tracker.Visor != visor.Owner
            || tracker.Jammed || tracker.Contacts.Length == 0)
            return;

        var leader = tracker.Contacts[0];
        if (!leader.Leader || leader.Visor != GetNetEntity(visor))
            return;

        // A distant wearer can be in the private roster without an entity on this client.
        for (var i = 1; i < tracker.Contacts.Length; i++)
        {
            var contact = tracker.Contacts[i];
            if (contact.Visor != target)
                continue;
            if (contact.Locked)
                return;

            var assignment = new TacticalVisorAssignment(contact.Role, contact.Fireteam);
            if (assignment.TryApply(order))
                ApplyAssignment((user, tracker), i, assignment);
            return;
        }
    }

    protected abstract void ApplyAssignment(Entity<TacticalVisorTrackerComponent> tracker, int index, TacticalVisorAssignment assignment);
}
