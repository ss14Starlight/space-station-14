using System.Linq;
using Content.Shared._Starlight.TacticalVisor;
using Content.Shared.Emp;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Popups;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs;

namespace Content.Server._Starlight.TacticalVisor;

/// <summary>
/// Maintains physical visor links for field squads and console-managed squads.
/// </summary>
public sealed partial class TacticalVisorLinkSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private ItemToggleSystem _toggle = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedToolSystem _tools = default!;
    [Dependency] private TacticalVisorSystem _visors = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        Subs.BuiEvents<TacticalVisorComponent>(TacticalVisorUiKey.Roles, subs =>
        {
            subs.Event<TacticalVisorAssignRoleMessage>(OnAssignRole);
            subs.Event<TacticalVisorAssignFireteamMessage>(OnAssignFireteam);
        });
        InitializeConsole();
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
            _popup.PopupEntity(Loc.GetString("tactical-visor-link-incompatible"), target, args.User);
            return;
        }

        if (HasComp<EmpDisabledComponent>(source) || HasComp<EmpDisabledComponent>(peer))
        {
            _popup.PopupEntity(Loc.GetString("tactical-visor-link-emp"), target, args.User);
            return;
        }

        TryComp<TacticalVisorLinkComponent>(source, out var sourceLink);
        var alreadyLinked = TryComp<TacticalVisorLinkComponent>(peer, out var peerLink);
        if ((HasComp<TacticalVisorRegistrationComponent>(source) || HasComp<TacticalVisorRegistrationComponent>(peer))
            && (!alreadyLinked || peerLink!.Leader != sourceLink?.Leader))
        {
            _popup.PopupEntity(Loc.GetString("tactical-visor-link-managed"), target, args.User);
            return;
        }
        if (alreadyLinked && peerLink!.Leader != sourceLink?.Leader)
        {
            _popup.PopupEntity(Loc.GetString("tactical-visor-link-other-squad"), target, args.User);
            return;
        }

        var members = GetRoster(sourceLink) ?? [source.Owner];
        if (!alreadyLinked && members.Count >= TacticalVisorComponent.MaxSquadSize)
        {
            _popup.PopupEntity(Loc.GetString("tactical-visor-link-full", ("max", TacticalVisorComponent.MaxSquadSize)), target, args.User);
            return;
        }

        // A wearer without a player cannot press their clothing action. A physical rescan also
        // lets the operator restart an already-linked visor after replacing its cell.
        var online = _toggle.TryActivate(peer.Owner, target.Owner, predicted: false, showPopup: false);
        if (!alreadyLinked)
        {
            members.Add(peer.Owner);
            UpdateRoster(members);
        }

        var localId = ReadIdLabel(args.User, Comp<TacticalVisorLinkComponent>(source));
        var peerId = ReadIdLabel(target, Comp<TacticalVisorLinkComponent>(peer));
        var confirmation = Loc.GetString(alreadyLinked ? "tactical-visor-link-already" : "tactical-visor-link-success",
            ("local", localId), ("peer", peerId));
        if (!online)
            confirmation = Loc.GetString("tactical-visor-link-check-cell", ("confirmation", confirmation));
        _popup.PopupEntity(confirmation, target, args.User);
        if (!alreadyLinked)
            _popup.PopupEntity(Loc.GetString("tactical-visor-link-success", ("local", peerId), ("peer", localId)), args.User, target);
    }

    private string ReadIdLabel(EntityUid wearer, TacticalVisorLinkComponent? link = null)
    {
        var (name, job) = _visors.ReadIdentity(wearer);
        if (link != null)
            link.RegisteredName = name;
        return Loc.GetString("tactical-visor-link-id", ("name", name), ("job", job));
    }

    private List<EntityUid>? GetRoster(TacticalVisorLinkComponent? link)
    {
        if (link == null || link.Members != null)
            return link?.Members;
        return TryComp<TacticalVisorLinkComponent>(link.Leader, out var leader) ? leader.Members : null;
    }

    private List<EntityUid>? GetCommandRoster(EntityUid visor, EntityUid wearer)
    {
        if (!TryComp<TacticalVisorLinkComponent>(visor, out var link) || link.Role != TacticalVisorRole.Captain
            || !HasComp<TacticalVisorDisplayComponent>(visor) || !_visors.IsWornBy(visor, wearer) || IsJammed(visor))
            return null;

        return link.Members;
    }

    [SubscribeLocalEvent]
    private void OnRoleUiAttempt(Entity<TacticalVisorComponent> ent, ref BoundUserInterfaceMessageAttempt args)
    {
        if (args.UiKey is TacticalVisorUiKey.Roles && GetCommandRoster(ent, args.Actor) == null)
            args.Cancel();
    }

    private void OnAssignRole(Entity<TacticalVisorComponent> ent, ref TacticalVisorAssignRoleMessage args)
    {
        if (GetCommandRoster(ent, args.Actor) is not { } members || !TryGetEntity(args.Visor, out var target)
            || IsLocked(target.Value))
            return;

        SetMemberRole(members, target.Value, args.Role);
    }

    private void OnAssignFireteam(Entity<TacticalVisorComponent> ent, ref TacticalVisorAssignFireteamMessage args)
    {
        if (GetCommandRoster(ent, args.Actor) is not { } members || !TryGetEntity(args.Visor, out var target)
            || IsLocked(target.Value))
            return;

        SetFireteam(members, target.Value, args.Team);
    }

    private bool IsLocked(EntityUid visor)
        => TryComp<TacticalVisorRegistrationComponent>(visor, out var registration) && registration.Locked;

    private void SetFireteam(List<EntityUid> members, EntityUid target, TacticalVisorFireteam team)
    {
        if (team is not (TacticalVisorFireteam.A or TacticalVisorFireteam.B) || !members.Contains(target)
            || !TryComp<TacticalVisorLinkComponent>(target, out var link)
            || link.ActiveFireteam == TacticalVisorFireteam.None || link.ActiveFireteam == team)
            return;

        link.Fireteam = team;
        RefreshTracker(members);
    }

    private void SetMemberRole(List<EntityUid> members, EntityUid target, TacticalVisorRole role)
    {
        if (target == members[0] || !members.Contains(target)
            || !TryComp<TacticalVisorLinkComponent>(target, out var peer) || peer.AssignedRole == role
            || !TacticalVisorRoles.Assignable(peer.UsesFireteams).Contains(role))
            return;

        peer.AssignedRole = role;
        RefreshTracker(members);
    }

    [SubscribeLocalEvent]
    private void OnGetSquadVerbs(Entity<TacticalVisorLinkComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !_visors.IsWornBy(ent, args.User))
            return;

        var wearer = args.User;
        if (GetCommandRoster(ent, wearer) != null)
        {
            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString("tactical-visor-assign-roles"),
                Act = () => _ui.TryOpenUi(ent.Owner, TacticalVisorUiKey.Roles, wearer),
            });
        }

        if (IsLocked(ent))
            return;

        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("tactical-visor-leave"),
            Act = () =>
            {
                if (!_visors.IsWornBy(ent, wearer) || IsLocked(ent))
                    return;

                RemComp<TacticalVisorLinkComponent>(ent);
                _popup.PopupEntity(Loc.GetString("tactical-visor-left"), wearer, wearer);
            },
        });
    }

    [SubscribeLocalEvent]
    private void OnExamine(Entity<TacticalVisorLinkComponent> ent, ref ExaminedEvent args)
    {
        if (!_visors.IsWornBy(ent, args.Examiner) || !HasComp<TacticalVisorDisplayComponent>(ent)
            || GetRoster(ent.Comp) is not { } members)
            return;

        if (IsJammed(ent))
        {
            args.PushText(Loc.GetString("tactical-visor-jammed"));
            return;
        }

        foreach (var member in members)
        {
            var wearer = Transform(member).ParentUid;
            var id = HasComp<TacticalVisorDisplayComponent>(member) && _visors.IsWornBy(member, wearer) && !IsJammed(member)
                ? ReadIdLabel(wearer)
                : Loc.GetString("tactical-visor-link-offline");
            var link = Comp<TacticalVisorLinkComponent>(member);
            var role = link.Role.GetName(link.UsesFireteams);
            if (link.UsesFireteams)
            {
                var designation = TryComp<TacticalVisorRegistrationComponent>(member, out var assignment)
                    ? assignment.Unit.Designation(link.ActiveFireteam, assignment.Officer)
                    : link.ActiveFireteam == TacticalVisorFireteam.None ? null : link.ActiveFireteam.GetName();
                if (designation != null)
                    role = Loc.GetString("tactical-visor-position-role", ("unit", designation), ("role", role));
            }
            args.PushText(Loc.GetString("tactical-visor-roster-entry", ("role", role), ("id", id)));
        }
    }

    [SubscribeLocalEvent]
    private void OnLinkStartup(Entity<TacticalVisorLinkComponent> ent, ref ComponentStartup args)
    {
        if (ent.Comp.UsesFireteams || !TryComp<TacticalVisorComponent>(ent, out var device) || !device.UsesFireteams)
            return;

        // Blue visors saved before fireteams used the same role list as field visors.
        ent.Comp.Fireteam = TacticalVisorFireteam.A;
        ent.Comp.AssignedRole = ent.Comp.AssignedRole switch
        {
            TacticalVisorRole.Frontline => TacticalVisorRole.Medic,
            TacticalVisorRole.Support => TacticalVisorRole.Member,
            _ => ent.Comp.AssignedRole,
        };
    }

    [SubscribeLocalEvent]
    private void OnVisorShutdown(Entity<TacticalVisorComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        RemComp<TacticalVisorLinkComponent>(ent);
        RemComp<TacticalVisorRegistrationComponent>(ent);
    }

    [SubscribeLocalEvent]
    private void OnLinkShutdown(Entity<TacticalVisorLinkComponent> ent, ref ComponentShutdown args)
    {
        RemoveTracker(Transform(ent).ParentUid, ent.Owner);
        if (TryComp<TacticalVisorRegistrationComponent>(ent, out var registration))
        {
            registration.LastWearer = ent.Comp.RegisteredName ?? registration.LastWearer;
            registration.LastRole = ent.Comp.AssignedRole;
            registration.LastFireteam = ent.Comp.Fireteam;
            registration.Squad = TacticalVisorMoveMessage.Unassigned;
            registration.Officer = TacticalVisorOfficer.None;
        }
        SetSquadSize(ent.Owner, 0);
        if (GetRoster(ent.Comp) is not { } members || !members.Remove(ent.Owner))
            return;

        if (registration != null && ent.Comp.Members != null && members.Count > 0)
        {
            // In a managed squad, pass command to a regular member without displacing a specialist.
            var successor = members.FindIndex(uid => TryComp<TacticalVisorLinkComponent>(uid, out var link)
                && link.AssignedRole == TacticalVisorRole.Member);
            if (!ent.Comp.CommandVacant && successor > 0)
                (members[0], members[successor]) = (members[successor], members[0]);

            if (TryComp<TacticalVisorLinkComponent>(members[0], out var next))
                next.CommandVacant = ent.Comp.CommandVacant || successor < 0;
        }
        UpdateRoster(members);
    }

    private void UpdateRoster(List<EntityUid> members)
    {
        // A map or container deletion can terminate several members in the same tick.
        members.RemoveAll(uid => TerminatingOrDeleted(uid) || !HasComp<TacticalVisorComponent>(uid));
        if (members.Count == 1 && !HasComp<TacticalVisorRegistrationComponent>(members[0]))
        {
            RemComp<TacticalVisorLinkComponent>(members[0]);
            return;
        }

        foreach (var member in members)
        {
            var link = EnsureComp<TacticalVisorLinkComponent>(member);
            link.Leader = members[0];
            link.Members = member == link.Leader ? members : null;
            if (link.Members == null)
            {
                link.CommandVacant = false;
                link.LastContacts = [];
            }
            if (link.RegisteredName == null && TryComp<TacticalVisorRegistrationComponent>(member, out var registration))
                link.RegisteredName = registration.LastWearer;
            SetSquadSize(member, members.Count);
        }

        if (members.Count > 0)
            RefreshTracker(members);
    }

    private void SetSquadSize(EntityUid visor, int size)
    {
        if (TerminatingOrDeleted(visor) || !TryComp<TacticalVisorComponent>(visor, out var device)
            || device.LifeStage >= ComponentLifeStage.Stopping || device.SquadSize == size)
            return;

        device.SquadSize = size;
        Dirty(visor, device);
    }
}
