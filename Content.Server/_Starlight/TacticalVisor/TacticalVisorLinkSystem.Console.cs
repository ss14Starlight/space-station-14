using System.Linq;
using Content.Shared._Starlight.Computers.RemoteControl;
using Content.Shared._Starlight.TacticalVisor;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Mind.Components;
using Content.Shared.Power.EntitySystems;
using Robust.Shared.Player;

namespace Content.Server._Starlight.TacticalVisor;

public sealed partial class TacticalVisorLinkSystem
{
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;

    private void InitializeConsole()
        => Subs.BuiEvents<TacticalVisorConsoleComponent>(TacticalVisorUiKey.Administration, subs =>
        {
            subs.Event<BoundUIClosedEvent>(OnConsoleClosed);
            subs.Event<TacticalVisorRequestRosterMessage>(OnRequestRoster);
            subs.Event<TacticalVisorMoveMessage>(OnMoveVisor);
            subs.Event<TacticalVisorAssignRoleMessage>(OnConsoleRole);
            subs.Event<TacticalVisorAssignFireteamMessage>(OnConsoleFireteam);
            subs.Event<TacticalVisorLockMessage>(OnLockOrders);
            subs.Event<TacticalVisorOfficerMessage>(OnOfficer);
            subs.Event<TacticalVisorReleaseMessage>(OnReleaseVisor);
        });

    [SubscribeLocalEvent]
    private void OnConsoleStartup(Entity<TacticalVisorConsoleComponent> ent, ref ComponentStartup args)
    {
        // Older consoles only stored the unit on each registered visor.
        foreach (var uid in ent.Comp.Visors)
        {
            if (TryComp<TacticalVisorRegistrationComponent>(uid, out var registration) && registration.Squad > 0)
                ent.Comp.Squads.TryAdd(registration.Squad, registration.Unit);
        }
    }

    [SubscribeLocalEvent]
    private void OnRegisterVisor(Entity<TacticalVisorConsoleComponent> ent, ref InteractUsingEvent args)
    {
        var visor = args.Used;
        if (args.Handled || !TryComp<TacticalVisorComponent>(visor, out var device))
            return;

        args.Handled = true;
        if (!_power.IsPowered(ent.Owner))
        {
            _popup.PopupEntity(Loc.GetString("tactical-visor-console-no-power"), ent, args.User);
            return;
        }

        var registration = EnsureComp<TacticalVisorRegistrationComponent>(visor);
        if (registration.Console != ent.Owner)
        {
            if (TryComp<TacticalVisorConsoleComponent>(registration.Console, out var previous))
            {
                if (registration.Locked)
                {
                    _popup.PopupEntity(Loc.GetString("tactical-visor-console-locked"), ent, args.User);
                    return;
                }
                previous.Visors.Remove(visor);
            }
            RemComp<TacticalVisorLinkComponent>(visor);

            registration.Console = ent.Owner;
            registration.Number = ent.Comp.NextVisorNumber++;
            registration.Squad = TacticalVisorMoveMessage.Unassigned;
            registration.TransferCount = 0;
            registration.Locked = device.UsesFireteams;
            ent.Comp.Visors.Add(visor);
        }

        if (device.UsesFireteams)
        {
            EnsureFirstSquad(ent.Comp, 1);
            EnsureFirstSquad(ent.Comp, 2);
        }

        _popup.PopupEntity(Loc.GetString("tactical-visor-console-registered", ("number", registration.Number)), ent, args.User);
        RefreshConsole(ent);
    }

    [SubscribeLocalEvent]
    private void OnConsoleAttempt(Entity<TacticalVisorConsoleComponent> ent, ref BoundUserInterfaceMessageAttempt args)
    {
        if (args.UiKey is not TacticalVisorUiKey.Administration
            || (_power.IsPowered(ent.Owner) && CanReachConsole(args.Actor, ent.Owner)))
            return;

        args.Cancel();
        // A refresh can acknowledge the rejected move once the operator regains access.
        if (args.Message is TacticalVisorMoveMessage move)
            ent.Comp.LastMoveIds[args.Actor] = move.MoveId;
    }

    private bool CanReachConsole(EntityUid actor, EntityUid console)
    {
        // Check reach from the controlled body. Replies still belong to the operator's UI.
        var check = new RemoteControlInteractionCheckEvent(actor, console);
        RaiseLocalEvent(ref check);
        return check.RemoteEntity != null ? check.Allowed : _interaction.InRangeUnobstructed(actor, console);
    }

    private void OnConsoleClosed(Entity<TacticalVisorConsoleComponent> ent, ref BoundUIClosedEvent args)
        => ent.Comp.LastMoveIds.Remove(args.Actor);

    private void OnMoveVisor(Entity<TacticalVisorConsoleComponent> ent, ref TacticalVisorMoveMessage args)
    {
        if (TryGetRegistration(ent, args.Visor, args.Registration, out var visor) && args.Squad != args.Registration.Squad)
            AssignSquad(ent, visor, args);

        // A rejected move also completes the request, even though the roster hasn't changed.
        ent.Comp.LastMoveIds[args.Actor] = args.MoveId;
        RefreshConsole(ent, args.Actor);
    }

    private void AssignSquad(Entity<TacticalVisorConsoleComponent> ent, Entity<TacticalVisorRegistrationComponent> visor,
        TacticalVisorMoveMessage args)
    {
        var squad = args.Squad;
        var usesFireteams = Comp<TacticalVisorComponent>(visor).UsesFireteams;
        var unit = default(TacticalVisorSquad);
        List<EntityUid>? members = null;
        switch (squad)
        {
            case TacticalVisorMoveMessage.Unassigned:
                break;
            case TacticalVisorMoveMessage.NewSquad:
                if (!TryAllocateUnit(ent, args.Platoon, usesFireteams, out unit))
                    return;

                squad = ent.Comp.NextSquadNumber++;
                ent.Comp.Squads.Add(squad, unit);
                members = [];
                break;
            default:
                if (!ent.Comp.Squads.TryGetValue(squad, out unit))
                    return;

                members = FindConsoleSquad(ent, squad) ?? [];
                if (members.Count > 0 && Comp<TacticalVisorComponent>(members[0]).UsesFireteams != usesFireteams)
                {
                    _popup.PopupEntity(Loc.GetString("tactical-visor-link-incompatible"), ent, args.Actor);
                    return;
                }

                if (members.Count >= TacticalVisorComponent.MaxSquadSize)
                {
                    _popup.PopupEntity(Loc.GetString("tactical-visor-link-full", ("max", TacticalVisorComponent.MaxSquadSize)), ent, args.Actor);
                    return;
                }
                break;
        }

        MoveToSquad(visor, squad, unit, members);
    }

    private void MoveToSquad(Entity<TacticalVisorRegistrationComponent> visor, int squad, TacticalVisorSquad unit,
        List<EntityUid>? members)
    {
        // Removing the old link promotes its successor and clears the old assignment.
        var wasUnassigned = visor.Comp.Squad == TacticalVisorMoveMessage.Unassigned;
        var officer = visor.Comp.Platoon == unit.Platoon ? visor.Comp.Officer : TacticalVisorOfficer.None;
        RemComp<TacticalVisorLinkComponent>(visor);
        visor.Comp.Squad = squad;
        visor.Comp.TransferCount++;
        visor.Comp.Platoon = unit.Platoon;
        visor.Comp.SquadNumber = unit.Number;
        visor.Comp.Officer = officer;
        if (members == null)
            return;

        var link = EnsureComp<TacticalVisorLinkComponent>(visor);
        if (visor.Comp.LastFireteam != TacticalVisorFireteam.None)
            link.Fireteam = visor.Comp.LastFireteam;
        link.AssignedRole = visor.Comp.LastRole;
        link.CommandVacant = members.Count == 0 && link.AssignedRole != TacticalVisorRole.Member;

        members.Add(visor.Owner);
        UpdateRoster(members);

        if (wasUnassigned)
            ShowPowerHint(visor.Owner, Transform(visor).ParentUid);
    }

    private static void EnsureFirstSquad(TacticalVisorConsoleComponent console, int platoon)
    {
        var first = new TacticalVisorSquad(platoon, 1);
        if (!console.Squads.ContainsValue(first))
            console.Squads.Add(console.NextSquadNumber++, first);
    }

    private bool TryAllocateUnit(Entity<TacticalVisorConsoleComponent> ent, int platoon, bool usesFireteams, out TacticalVisorSquad unit)
    {
        unit = default;
        var nextPlatoon = 1;
        var nextSquad = 1;
        foreach (var current in ent.Comp.Squads.Values)
        {
            nextPlatoon = Math.Max(nextPlatoon, current.Platoon + 1);
            if (current.Platoon == platoon)
                nextSquad = Math.Max(nextSquad, current.Number + 1);
        }

        if (platoon == TacticalVisorMoveMessage.NewPlatoon && usesFireteams)
            platoon = nextPlatoon;
        else if (platoon != 1 && nextSquad == 1)
            return false;

        unit = new TacticalVisorSquad(platoon, nextSquad);
        return true;
    }

    private List<EntityUid>? FindConsoleSquad(Entity<TacticalVisorConsoleComponent> ent, int squad)
    {
        foreach (var uid in ent.Comp.Visors)
        {
            if (TryComp<TacticalVisorRegistrationComponent>(uid, out var registration) && registration.Squad == squad
                && TryComp<TacticalVisorLinkComponent>(uid, out var link) && link.Members != null)
                return link.Members;
        }
        return null;
    }

    private void OnConsoleRole(Entity<TacticalVisorConsoleComponent> ent, ref TacticalVisorAssignRoleMessage args)
        => ApplyConsoleOrder(ent, args.Visor, args.Registration, args);

    private void OnConsoleFireteam(Entity<TacticalVisorConsoleComponent> ent, ref TacticalVisorAssignFireteamMessage args)
        => ApplyConsoleOrder(ent, args.Visor, args.Registration, args);

    private void ApplyConsoleOrder(Entity<TacticalVisorConsoleComponent> ent, NetEntity target,
        TacticalVisorRegistration? registration, BoundUserInterfaceMessage order)
    {
        if (registration is not { Squad: > 0 } selected || !TryGetRegistration(ent, target, selected, out var visor)
            || !TryComp<TacticalVisorLinkComponent>(visor, out var link) || GetRoster(link) is not { } members
            || !members.Contains(visor.Owner))
        {
            RefreshConsole(ent, order.Actor);
            return;
        }

        if (order is TacticalVisorAssignRoleMessage { Role: TacticalVisorRole.Captain } && link.Role != TacticalVisorRole.Captain)
        {
            _ui.CloseUi(members[0], TacticalVisorUiKey.Roles);
            link.CommandVacant = false;
            members.Remove(visor.Owner);
            members.Insert(0, visor.Owner);
            UpdateRoster(members);
        }
        else if (link.Role == TacticalVisorRole.Captain && order is TacticalVisorAssignRoleMessage role
            && TacticalVisorRoles.Assignable(link.UsesFireteams).Contains(role.Role))
        {
            _ui.CloseUi(visor.Owner, TacticalVisorUiKey.Roles);
            link.CommandVacant = true;
            link.AssignedRole = role.Role;
            RefreshTracker(members);
        }
        else
        {
            var assignment = new TacticalVisorAssignment(link.Role, link.ActiveFireteam);
            if (assignment.TryApply(order))
                UpdateAssignment(link, members, assignment);
        }

        RefreshConsole(ent, order.Actor);
    }

    private void OnLockOrders(Entity<TacticalVisorConsoleComponent> ent, ref TacticalVisorLockMessage args)
    {
        if (!TryGetRegistration(ent, args.Visor, args.Registration, out var visor)
            || !Comp<TacticalVisorComponent>(visor).UsesFireteams)
            return;

        visor.Comp.Locked = args.Locked;
        if (TryComp<TacticalVisorLinkComponent>(visor, out var link) && GetRoster(link) is { } members)
            RefreshTracker(members);
        RefreshConsole(ent);
    }

    private void OnOfficer(Entity<TacticalVisorConsoleComponent> ent, ref TacticalVisorOfficerMessage args)
    {
        if (!TryGetRegistration(ent, args.Visor, args.Registration, out var visor)
            || visor.Comp.Squad == TacticalVisorMoveMessage.Unassigned
            || !Comp<TacticalVisorComponent>(visor).UsesFireteams || args.Officer == visor.Comp.Officer
            || args.Officer is not (TacticalVisorOfficer.None or TacticalVisorOfficer.PlatoonCommander or TacticalVisorOfficer.PlatoonSergeant))
            return;

        // Each platoon has one commander and one sergeant, independent of squad leadership.
        if (args.Officer != TacticalVisorOfficer.None)
        {
            foreach (var uid in ent.Comp.Visors)
            {
                if (TryComp<TacticalVisorRegistrationComponent>(uid, out var other) && other.Platoon == visor.Comp.Platoon
                    && other.Officer == args.Officer)
                {
                    other.Officer = TacticalVisorOfficer.None;
                    if (other.Squad != visor.Comp.Squad && FindConsoleSquad(ent, other.Squad) is { } oldSquad)
                        RefreshTracker(oldSquad);
                }
            }
        }

        visor.Comp.Officer = args.Officer;
        if (FindConsoleSquad(ent, visor.Comp.Squad) is { } squad)
            RefreshTracker(squad);
        RefreshConsole(ent);
    }

    private void OnReleaseVisor(Entity<TacticalVisorConsoleComponent> ent, ref TacticalVisorReleaseMessage args)
    {
        if (!TryGetRegistration(ent, args.Visor, args.Registration, out var visor))
            return;

        RemComp<TacticalVisorLinkComponent>(visor);
        RemComp<TacticalVisorRegistrationComponent>(visor);
        RefreshConsole(ent);
    }

    /// <summary>Reject orders from a stale roster or another console.</summary>
    private bool TryGetRegistration(EntityUid console, NetEntity target, TacticalVisorRegistration selected,
        out Entity<TacticalVisorRegistrationComponent> visor)
    {
        if (TryGetEntity(target, out var uid) && TryComp<TacticalVisorRegistrationComponent>(uid, out var registration)
            && registration.Console == console && registration.Snapshot == selected && !TerminatingOrDeleted(uid.Value))
        {
            visor = (uid.Value, registration);
            return true;
        }
        visor = default;
        return false;
    }

    [SubscribeLocalEvent]
    private void OnRegistrationStartup(Entity<TacticalVisorRegistrationComponent> ent, ref ComponentStartup args)
        => SetManaged(ent.Owner, true);

    private void SetManaged(EntityUid visor, bool managed)
    {
        if (!TryComp<TacticalVisorComponent>(visor, out var device) || device.Managed == managed
            || device.LifeStage >= ComponentLifeStage.Stopping)
            return;

        device.Managed = managed;
        Dirty(visor, device);
    }

    [SubscribeLocalEvent]
    private void OnRegisteredEquipped(Entity<TacticalVisorRegistrationComponent> ent, ref GotEquippedEvent args)
    {
        var wearer = args.EquipTarget;
        if (!_visors.IsWornBy(ent.Owner, wearer))
            return;

        ent.Comp.LastWearer = _visors.ReadIdentity(wearer).Name;
        // Unclaimed bodies cannot use the clothing action. Only physical equip can start
        // their visor here, so a later console transfer preserves the wearer's power choice.
        if (!HasComp<ActorComponent>(wearer) && (!TryComp<MindContainerComponent>(wearer, out var mind) || !mind.HasMind))
            _toggle.TryActivate(ent.Owner, wearer, predicted: false, showPopup: false);
        else if (ent.Comp.Squad != TacticalVisorMoveMessage.Unassigned)
            ShowPowerHint(ent.Owner, wearer);
    }

    private void ShowPowerHint(EntityUid visor, EntityUid wearer)
    {
        if (HasComp<ActorComponent>(wearer) && !_toggle.IsActivated(visor) && _visors.IsWornBy(visor, wearer))
            _popup.PopupEntity(Loc.GetString("tactical-visor-console-power-hint"), wearer, wearer);
    }

    [SubscribeLocalEvent]
    private void OnRegisteredUnequipped(Entity<TacticalVisorRegistrationComponent> ent, ref GotUnequippedEvent args)
    {
        if ((args.SlotFlags & (SlotFlags.EYES | SlotFlags.HEAD)) == 0)
            return;

        ent.Comp.LastWearer = _visors.ReadIdentity(args.EquipTarget).Name;
    }

    [SubscribeLocalEvent]
    private void OnExamineRegistration(Entity<TacticalVisorRegistrationComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
        {
            args.PushText(Loc.GetString("tactical-visor-console-tag", ("number", ent.Comp.Number)));
            if (ent.Comp.Locked)
                args.PushText(Loc.GetString("tactical-visor-console-locked"));
        }
    }

    [SubscribeLocalEvent]
    private void OnRegistrationShutdown(Entity<TacticalVisorRegistrationComponent> ent, ref ComponentShutdown args)
    {
        SetManaged(ent.Owner, false);
        if (TryComp<TacticalVisorConsoleComponent>(ent.Comp.Console, out var console))
            console.Visors.Remove(ent.Owner);

        if (!HasComp<TacticalVisorLinkComponent>(ent))
            RemoveTracker(Transform(ent).ParentUid, ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnConsoleShutdown(Entity<TacticalVisorConsoleComponent> ent, ref ComponentShutdown args)
    {
        // A destroyed console releases its equipment. Established squads keep their local links.
        foreach (var uid in ent.Comp.Visors.ToArray())
        {
            if (!TryComp<TacticalVisorRegistrationComponent>(uid, out var registration) || registration.Console != ent.Owner)
                continue;

            RemComp<TacticalVisorRegistrationComponent>(uid);
            if (TryComp<TacticalVisorLinkComponent>(uid, out var link) && link.Members != null)
            {
                link.CommandVacant = false;
                if (link.Members.Count == 1)
                    RemComp<TacticalVisorLinkComponent>(uid);
            }
        }
    }

    private void OnRequestRoster(Entity<TacticalVisorConsoleComponent> ent, ref TacticalVisorRequestRosterMessage args)
        => RefreshConsole(ent, args.Actor);

    private void UpdateConsoles()
    {
        var registrations = AllEntityQuery<TacticalVisorDisplayComponent, TacticalVisorRegistrationComponent>();
        while (registrations.MoveNext(out var uid, out _, out var registration))
        {
            if (registration.Squad != TacticalVisorMoveMessage.Unassigned)
                continue;

            var transform = Transform(uid);
            var wearer = transform.ParentUid;
            if (_visors.IsWornBy((uid, transform), wearer))
                UpdateReceiver(wearer, uid, registration.Unit, []);
        }

        var consoles = EntityQueryEnumerator<TacticalVisorConsoleComponent>();
        while (consoles.MoveNext(out var uid, out var console))
            RefreshConsole((uid, console));
    }

    private void RefreshConsole(Entity<TacticalVisorConsoleComponent> ent, EntityUid? requester = null)
    {
        UpdateSquadMarkers(ent.Comp);
        if (!_ui.IsUiOpen(ent.Owner, TacticalVisorUiKey.Administration))
            return;

        var rows = ReadConsoleRoster(ent);
        if (ent.Comp.LastRoster.AsSpan().SequenceEqual(rows))
        {
            if (requester is { } user)
                SendRoster(ent, user);
            return;
        }

        ent.Comp.LastRoster = rows;
        foreach (var actor in _ui.GetActors(ent.Owner, TacticalVisorUiKey.Administration))
            SendRoster(ent, actor);
    }

    private void SendRoster(Entity<TacticalVisorConsoleComponent> ent, EntityUid actor)
    {
        var moveId = ent.Comp.LastMoveIds.GetValueOrDefault(actor);
        var roster = new TacticalVisorRosterMessage(ent.Comp.LastRoster, ent.Comp.Squads, moveId);
        _ui.ServerSendUiMessage(ent.Owner, TacticalVisorUiKey.Administration, roster, actor);
    }

    private TacticalVisorConsoleRow[] ReadConsoleRoster(Entity<TacticalVisorConsoleComponent> ent)
    {
        var rows = new List<TacticalVisorConsoleRow>(ent.Comp.Visors.Count);
        foreach (var uid in ent.Comp.Visors)
        {
            if (!TryComp<TacticalVisorRegistrationComponent>(uid, out var registration))
                continue;

            var transform = Transform(uid);
            var wearer = transform.ParentUid;
            if (_visors.IsWornBy((uid, transform), wearer))
                registration.LastWearer = _visors.ReadIdentity(wearer).Name;
            TryComp<TacticalVisorLinkComponent>(uid, out var link);
            rows.Add(new TacticalVisorConsoleRow(GetNetEntity(uid), registration.Snapshot,
                registration.LastWearer ?? Loc.GetString("tactical-visor-unregistered"), registration.Unit,
                link?.Role ?? registration.LastRole, Comp<TacticalVisorComponent>(uid).UsesFireteams,
                link?.ActiveFireteam ?? registration.LastFireteam, registration.Locked, registration.Officer));
        }
        return rows.ToArray();
    }
}
