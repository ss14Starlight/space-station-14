using Content.Shared._Starlight.TacticalVisor;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Verbs;

namespace Content.Server._Starlight.TacticalVisor;

/// <summary>
/// Maintains physical visor links for field squads and console-managed squads.
/// </summary>
public sealed partial class TacticalVisorLinkSystem : SharedTacticalVisorLinkSystem
{
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        InitializeConsole();
    }

    // The displayed count can be out of date while a saved squad is being restored.
    protected override int GetSquadSize(Entity<TacticalVisorComponent> visor)
        => TryComp<TacticalVisorLinkComponent>(visor, out var link) ? GetRoster(link)?.Count ?? 1 : 0;

    protected override bool CanRescan(EntityUid user, Entity<TacticalVisorComponent> source, Entity<TacticalVisorComponent> peer)
    {
        if (TryComp<TacticalVisorLinkComponent>(source, out var link)
            && TryComp<TacticalVisorLinkComponent>(peer, out var other) && link.Leader == other.Leader)
            return true;

        var reason = source.Comp.Managed || peer.Comp.Managed ? "tactical-visor-link-managed" : "tactical-visor-link-other-squad";
        _popup.PopupEntity(Loc.GetString(reason), Transform(peer).ParentUid, user);
        return false;
    }

    protected override void OnPaired(EntityUid source, EntityUid peer, InteractUsingEvent args, bool rescan, bool online)
    {
        if (!rescan)
        {
            TryComp<TacticalVisorLinkComponent>(source, out var link);
            var members = GetRoster(link) ?? [source];
            members.Add(peer);
            UpdateRoster(members);
        }

        var localId = ReadIdLabel(args.User, Comp<TacticalVisorLinkComponent>(source));
        var peerId = ReadIdLabel(args.Target, Comp<TacticalVisorLinkComponent>(peer));
        var confirmation = Loc.GetString(rescan ? "tactical-visor-link-already" : "tactical-visor-link-success",
            ("local", localId), ("peer", peerId));
        if (!online)
            confirmation = Loc.GetString("tactical-visor-link-check-cell", ("confirmation", confirmation));
        _popup.PopupEntity(confirmation, args.Target, args.User);
        if (!rescan)
            _popup.PopupEntity(Loc.GetString("tactical-visor-link-success", ("local", peerId), ("peer", localId)), args.User, args.Target);
    }

    private string ReadIdLabel(EntityUid wearer, TacticalVisorLinkComponent? link = null)
    {
        var (name, job) = _visors.ReadIdentity(wearer);
        link?.RegisteredName = name;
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

    protected override void ApplyAssignment(Entity<TacticalVisorTrackerComponent> tracker, int index, TacticalVisorAssignment assignment)
    {
        var contact = tracker.Comp.Contacts[index];
        // The console may have transferred or locked this visor since the last report.
        if (GetCommandRoster(tracker.Comp.Visor, tracker.Owner) is not { } members
            || !TryGetEntity(contact.Visor, out var target) || target == tracker.Comp.Visor
            || !members.Contains(target.Value) || IsLocked(target.Value)
            || !TryComp<TacticalVisorLinkComponent>(target, out var link)
            || link.Role != contact.Role || link.ActiveFireteam != contact.Fireteam)
            return;

        UpdateAssignment(link, members, assignment);
    }

    private void UpdateAssignment(TacticalVisorLinkComponent link, List<EntityUid> members, TacticalVisorAssignment assignment)
    {
        link.AssignedRole = assignment.Role;
        link.Fireteam = assignment.Fireteam;
        RefreshTracker(members);
    }

    private bool IsLocked(EntityUid visor)
        => TryComp<TacticalVisorRegistrationComponent>(visor, out var registration) && registration.Locked;

    [SubscribeLocalEvent]
    private void OnGetSquadVerbs(Entity<TacticalVisorLinkComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !_visors.IsWornBy(ent.Owner, args.User))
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
                if (!_visors.IsWornBy(ent.Owner, wearer) || IsLocked(ent))
                    return;

                RemComp<TacticalVisorLinkComponent>(ent);
                _popup.PopupEntity(Loc.GetString("tactical-visor-left"), wearer, wearer);
            },
        });
    }

    [SubscribeLocalEvent]
    private void OnExamine(Entity<TacticalVisorLinkComponent> ent, ref ExaminedEvent args)
    {
        if (!_visors.IsWornBy(ent.Owner, args.Examiner) || !HasComp<TacticalVisorDisplayComponent>(ent)
            || GetRoster(ent.Comp) is not { } members)
            return;

        if (IsJammed(ent))
        {
            args.PushText(Loc.GetString("tactical-visor-jammed"));
            return;
        }

        foreach (var member in members)
        {
            var transform = Transform(member);
            var wearer = transform.ParentUid;
            var id = HasComp<TacticalVisorDisplayComponent>(member) && _visors.IsWornBy((member, transform), wearer) && !IsJammed(member)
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

        var outgoingLeader = registration != null && ent.Comp.Members != null ? ent.Comp : null;
        UpdateRoster(members, outgoingLeader);
    }

    private void UpdateRoster(List<EntityUid> members, TacticalVisorLinkComponent? outgoingLeader = null)
    {
        // A container deletion can terminate the leader and several potential successors at once.
        members.RemoveAll(uid => TerminatingOrDeleted(uid) || !HasComp<TacticalVisorComponent>(uid));
        if (members.Count == 0)
            return;

        if (outgoingLeader != null)
        {
            // In a managed squad, pass command to a regular member without displacing a specialist.
            var successor = members.FindIndex(uid => TryComp<TacticalVisorLinkComponent>(uid, out var link)
                && link.AssignedRole == TacticalVisorRole.Member);
            if (!outgoingLeader.CommandVacant && successor > 0)
                (members[0], members[successor]) = (members[successor], members[0]);

            if (TryComp<TacticalVisorLinkComponent>(members[0], out var next))
                next.CommandVacant = outgoingLeader.CommandVacant || successor < 0;
        }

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

        RefreshTracker(members);
    }
}
