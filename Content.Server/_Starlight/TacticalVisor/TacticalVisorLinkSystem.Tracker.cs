using Content.Shared._Starlight.TacticalVisor;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.DeviceNetwork.Events;
using Content.Shared.Inventory.Events;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Shared.Collections;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.TacticalVisor;

public sealed partial class TacticalVisorLinkSystem
{
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private DamageableSystem _damageable = default!;

    private static readonly TimeSpan TrackerInterval = TimeSpan.FromSeconds(0.5);
    private TimeSpan _nextTrackerUpdate;
    private ValueList<TacticalVisorContact> _contacts;
    private ValueList<TacticalVisorMarker> _markers;

    [SubscribeLocalEvent]
    private void OnWearerStateChanged(Entity<TacticalVisorTrackerComponent> ent, ref MobStateChangedEvent args)
    {
        if (TryComp<TacticalVisorLinkComponent>(ent.Comp.Visor, out var link) && GetRoster(link) is { } members)
            RefreshTracker(members);
    }

    public override void Update(float frameTime)
    {
        if (_timing.CurTime < _nextTrackerUpdate)
            return;

        _nextTrackerUpdate = _timing.CurTime + TrackerInterval;
        // The roster can live on a stored or paused leader visor while other wearers are still active.
        var squads = AllEntityQuery<TacticalVisorLinkComponent>();
        while (squads.MoveNext(out var link))
        {
            if (link.Members is { Count: > 0 } members)
                RefreshTracker(members);
        }
        UpdateConsoles();
    }

    private void RefreshTracker(List<EntityUid> members)
    {
        if (members.Count == 0 || !TryComp<TacticalVisorComponent>(members[0], out var leader))
            return;

        // Old saves can contain both models. Keep the roster holder's network and return
        // incompatible console visors to Unassigned before sending any squad reports.
        var originalCount = members.Count;
        for (var i = members.Count - 1; i > 0; i--)
        {
            var uid = members[i];
            if (TryComp<TacticalVisorComponent>(uid, out var peer) && peer.UsesFireteams == leader.UsesFireteams)
                continue;

            members.RemoveAt(i);
            RemComp<TacticalVisorLinkComponent>(uid);
        }

        if (members.Count != originalCount)
        {
            UpdateRoster(members);
            return;
        }

        TacticalVisorSquad? consoleSquad = TryComp<TacticalVisorRegistrationComponent>(members[0], out var registration)
            ? registration.Unit : null;
        _contacts.Clear();
        foreach (var visor in members)
        {
            var link = Comp<TacticalVisorLinkComponent>(visor);
            var wearer = Transform(visor).ParentUid;
            var worn = _visors.IsWornBy(visor, wearer);
            var online = worn && HasComp<TacticalVisorDisplayComponent>(visor);
            if (online && IsJammed(visor))
            {
                // Keep the assignment, but stop both directions of the link.
                UpdateReceiver(wearer, visor, consoleSquad, [], jammed: true);
                online = false;
            }

            if (online)
                link.RegisteredName = _visors.ReadIdentity(wearer).Name;

            TryComp<TacticalVisorRegistrationComponent>(visor, out var assignment);
            _contacts.Add(new TacticalVisorContact(
                GetNetEntity(visor), link.RegisteredName ?? Loc.GetString("tactical-visor-unregistered"), link.Role,
                online ? GetNetEntity(wearer) : null, online ? _transform.GetMapCoordinates(wearer) : null,
                online ? ReadCondition(wearer, link.UsesFireteams) : TacticalVisorCondition.Unknown,
                link.UsesFireteams, link.ActiveFireteam, assignment?.Locked == true, assignment?.Officer ?? TacticalVisorOfficer.None));
        }

        var roster = Comp<TacticalVisorLinkComponent>(members[0]);
        if (!_contacts.Span.SequenceEqual(roster.LastContacts))
            roster.LastContacts = _contacts.ToArray();

        var contacts = roster.LastContacts;
        for (var i = 0; i < contacts.Length; i++)
        {
            if (contacts[i].Wearer is { } receiver)
                UpdateReceiver(GetEntity(receiver), members[i], consoleSquad, contacts);
        }
    }

    private bool IsJammed(EntityUid visor)
    {
        if (Count<DeviceNetworkJammerComponent>() == 0)
            return false;

        // Check the wireless endpoint once, before sharing its report with the entire squad.
        var transform = Transform(visor);
        var attempt = new BeforePacketSentEvent(visor, transform, _transform.GetWorldPosition(transform),
            nameof(DeviceNetworkComponent.DeviceNetIdDefaults.Wireless), frequency: 0);
        RaiseLocalEvent(visor, attempt, broadcast: false);
        return attempt.Cancelled;
    }

    private void UpdateReceiver(EntityUid wearer, EntityUid visor, TacticalVisorSquad? squad,
        TacticalVisorContact[] contacts, bool jammed = false)
    {
        var tracker = EnsureComp<TacticalVisorTrackerComponent>(wearer);
        if (tracker.Visor != visor || tracker.ConsoleSquad != squad || tracker.Jammed != jammed)
        {
            if (jammed)
                _ui.CloseUi(visor, TacticalVisorUiKey.Roles);

            tracker.Visor = visor;
            tracker.ConsoleSquad = squad;
            tracker.Jammed = jammed;
            tracker.Contacts = contacts;
            tracker.Markers = [];
            Dirty(wearer, tracker);
            return;
        }

        if (tracker.Contacts == contacts)
            return;
        tracker.Contacts = contacts;
        DirtyField(wearer, tracker, nameof(tracker.Contacts));
    }

    private void UpdateSquadMarkers(TacticalVisorConsoleComponent console)
    {
        _markers.Clear();
        foreach (var uid in console.Visors)
        {
            if (TerminatingOrDeleted(uid) || !TryComp<TacticalVisorLinkComponent>(uid, out var link) || !link.UsesFireteams
                || !HasComp<TacticalVisorDisplayComponent>(uid)
                || !TryComp<TacticalVisorRegistrationComponent>(uid, out var registration))
                continue;

            var wearer = Transform(uid).ParentUid;
            if (!TryComp<TacticalVisorTrackerComponent>(wearer, out var receiver) || receiver.Visor != uid
                || receiver.Jammed || receiver.ConsoleSquad is not { Number: > 0 } unit)
                continue;

            _markers.Add(new TacticalVisorMarker(GetNetEntity(wearer), unit, link.ActiveFireteam, registration.Officer));
        }

        // Share one immutable set per console. Walking only dirties a squad's own contacts.
        if (!_markers.Span.SequenceEqual(console.Markers))
            console.Markers = _markers.ToArray();

        foreach (var marker in console.Markers)
        {
            var wearer = GetEntity(marker.Wearer);
            var tracker = Comp<TacticalVisorTrackerComponent>(wearer);
            if (tracker.Markers == console.Markers)
                continue;
            tracker.Markers = console.Markers;
            DirtyField(wearer, tracker, nameof(tracker.Markers));
        }
    }

    private TacticalVisorCondition ReadCondition(EntityUid wearer, bool usesFireteams)
    {
        if (!TryComp<MobStateComponent>(wearer, out var mob))
            return TacticalVisorCondition.Unknown;

        return mob.CurrentState switch
        {
            MobState.Dead => TacticalVisorCondition.Dead,
            MobState.Critical or MobState.SoftCritical => TacticalVisorCondition.Critical,
            MobState.Alive when usesFireteams => TacticalVisorCondition.Healthy,
            MobState.Alive when TryComp<DamageableComponent>(wearer, out var damage) =>
                _damageable.GetTotalDamage((wearer, damage)) > 0 ? TacticalVisorCondition.Hurt : TacticalVisorCondition.Healthy,
            _ => TacticalVisorCondition.Unknown,
        };
    }

    [SubscribeLocalEvent]
    private void OnDisplayShutdown(Entity<TacticalVisorDisplayComponent> ent, ref ComponentShutdown args)
    {
        RemoveTracker(Transform(ent).ParentUid, ent.Owner);
        if (TryComp<TacticalVisorRegistrationComponent>(ent, out var registration)
            && TryComp<TacticalVisorConsoleComponent>(registration.Console, out var console))
            UpdateSquadMarkers(console);
    }

    [SubscribeLocalEvent]
    private void OnTrackerUnequipped(Entity<TacticalVisorComponent> ent, ref GotUnequippedEvent args)
        => RemoveTracker(args.EquipTarget, ent.Owner);

    private void RemoveTracker(EntityUid wearer, EntityUid visor)
    {
        _ui.CloseUi(visor, TacticalVisorUiKey.Roles);
        if (TryComp<TacticalVisorTrackerComponent>(wearer, out var tracker) && tracker.Visor == visor)
            RemComp<TacticalVisorTrackerComponent>(wearer);
    }
}
