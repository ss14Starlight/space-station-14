// ReSharper disable CheckNamespace

using Content.Server._Starlight.Achievement;
using Content.Server._Starlight.GameTicking;
using Content.Server._Starlight.Revolutionary.Components;
using Content.Server._Starlight.Statistics;
using Content.Server.AlertLevel;
using Content.Server.Antag;
using Content.Server.Chat.Systems;
using Content.Server.GameTicking.Rules.Components;
using Content.Server.Revolutionary.Components;
using Content.Server.Shuttles.Components;
using Content.Server.StationEvents.Components;
using Content.Server.Store.Systems;
using Content.Shared._Starlight.Implants.Components;
using Content.Shared._Starlight.Revolutionary.Components;
using Content.Shared.FixedPoint;
using Content.Shared.GameTicking.Components;
using Content.Shared.IdentityManagement;
using Content.Shared.Implants.Components;
using Content.Shared.Popups;
using Content.Shared.Revolutionary.Components;
using Content.Shared.Roles.Components;
using Content.Shared.Station.Components;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.GameTicking.Rules;

public sealed partial class RevolutionaryRuleSystem
{
    [Dependency] private AchievementSystem _achievements = default!;
    [Dependency] private AlertLevelSystem _alert = default!;
    [Dependency] private ChatSystem _chatSystem = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSystem = default!;
    [Dependency] private RoundStatisticsSystem _roundStatistics = default!;
    [Dependency] private SharedAudioSystem _audioSystem = default!;
    [Dependency] private SpecialLobbyContentSystem _specialLobbyContent = default!;
    [Dependency] private StoreSystem _store = default!;

    private static readonly SoundSpecifier _victorySound = new SoundPathSpecifier("/Audio/_Starlight/Effects/sov_choir_global.ogg");
    private static readonly SoundSpecifier _deconversionSound = new SoundPathSpecifier("/Audio/_Starlight/Misc/rev_end.ogg");

    // last time at least 1 command member was on station
    private TimeSpan _commandLastTimeOnStation = default;

    private static readonly string[] _results =
    {
        "ReverseStalemate",
        "RevsWin",
        "RevsLose",
        "Stalemate"
    };

    private void InitializeStarlight()
    {
        SubscribeLocalEvent<HeadRevolutionaryComponent, ComponentInit>(OnHeadRevStartup);
        SubscribeLocalEvent<RevolutionaryRuleComponent, AfterAntagEntitySelectedEvent>(OnAfterAntagEntitySelected);
    }

    private void OnAfterAntagEntitySelected(EntityUid uid, RevolutionaryRuleComponent comp, ref AfterAntagEntitySelectedEvent args)
    {
        // Send a custom briefing with the character's name
        var name = Identity.Name(args.EntityUid, EntityManager);
        _antag.SendBriefing(args.Session, Loc.GetString("head-rev-role-greeting", ("name", name)), Color.LightYellow, new SoundPathSpecifier("/Audio/Ambience/Antag/headrev_start.ogg"));
    }

    private void OnRevolutionVictory(EntityUid uid, GameRuleComponent gameRule)
    {
        _roundEnd.CancelRoundEndCountdown(null, null, false);
        AwardRevolutionaryVictoryAchievements();

        // Play the revolutionary end sound globally
        var filter = Filter.Broadcast();
        _audioSystem.PlayGlobal(_victorySound, filter, false);

        // First, end the game rule
        GameTicker.EndGameRule(uid, gameRule);

        // Check if the emergency shuttle is already called (not just arrived)
        if (_roundEnd.IsRoundEndRequested())
        {
            // If the shuttle is already called, we need to recall it
            // Cancel the current shuttle call - force it with false for checkCooldown
            _roundEnd.CancelRoundEndCountdown(null, null, false);
        }

        // Use a safer approach for scheduling the announcements
        // Schedule the first announcement after 7 seconds
        Timer.Spawn(TimeSpan.FromSeconds(7), () =>
        {
            try
            {
                // Send Central Command announcement
                _chatSystem.DispatchGlobalAnnouncement(
                    Loc.GetString("central-command-revolution-announcement"),
                    Loc.GetString("central-command-sender"),
                    true,
                    new SoundPathSpecifier("/Audio/_Starlight/Announcements/announce_broken.ogg"),
                    Color.Red
                );

                // Remove event schedulers
                RemoveEventSchedulers();
            }
            catch (Exception ex)
            {
                Log.Error($"Error during first announcement: {ex}");
            }
        });

        // Schedule the second announcement separately after 22 seconds (7 + 15)
        Timer.Spawn(TimeSpan.FromSeconds(32), () =>
        {
            try
            {
                // Send Soviet People's Commissariat announcement
                _chatSystem.DispatchGlobalAnnouncement(
                    Loc.GetString("soviet-commissariat-revolution-announcement"),
                    Loc.GetString("soviet-commissariat-sender"),
                    true,
                    new SoundPathSpecifier("/Audio/_Starlight/Announcements/sov_announce.ogg"),
                    Color.Yellow
                );

                // Wait a short time to ensure the announcement is heard before ending the round
                Timer.Spawn(TimeSpan.FromSeconds(4), () =>
                {
                    // Set special lobby content for revolutionary victory using the modular system
                    _specialLobbyContent.SetSpecialLobbyContent(uid);

                    // End the round
                    // _audioSystem.PlayGlobal("/Audio/_Starlight/Misc/sov_win.ogg", filter, false);
                    _roundEnd.EndRound();
                });
            }
            catch (Exception ex)
            {
                Log.Error($"Error during second announcement: {ex}");
                // Still try to end the round even if the announcement fails
                _roundEnd.EndRound();
            }
        });
    }

    private void AwardRevolutionaryVictoryAchievements()
    {
        foreach (var session in _player.Sessions)
        {
            if (session.AttachedEntity is not { } attached)
                continue;

            if (!_mind.TryGetMind(session.UserId, out var mindId, out _)
                || mindId is not { } resolvedMindId)
                continue;

            if (!_role.MindHasRole<RevolutionaryRoleComponent>(resolvedMindId)
                && !HasComp<HeadRevolutionaryComponent>(attached))
            {
                continue;
            }

            _achievements.QueueUnlockAchievement(attached, "viva");
        }
    }

    private void OnHeadRevStartup(EntityUid uid, HeadRevolutionaryComponent comp, ComponentInit args)
    {
        EnsureHeadStore(uid);
        _npcFaction.AddFaction(uid, RevolutionaryNpcFaction);
    }

    /// <summary>
    /// Returns the nullspace store for a head revolutionary, spawning it if this rule does not have one yet.
    /// </summary>
    public EntityUid EnsureHeadStore(EntityUid head)
    {
        var rules = EntityQueryEnumerator<RevolutionaryRuleComponent>();
        while (rules.MoveNext(out _, out var rule))
        {
            if (rule.HeadStores.TryGetValue(head, out var existing) && Exists(existing))
            {
                AssignHeadStoreOwner(head, existing);
                return existing;
            }

            var store = Spawn("USSPHeadUplinkStore", MapCoordinates.Nullspace);
            rule.HeadStores[head] = store;
            AssignHeadStoreOwner(head, store);
            return store;
        }

        var orphan = Spawn("USSPHeadUplinkStore", MapCoordinates.Nullspace);
        AssignHeadStoreOwner(head, orphan);
        return orphan;
    }

    /// <summary>
    /// Every head revolutionary store currently held by a revolutionary rule.
    /// </summary>
    public IEnumerable<EntityUid> EnumerateHeadStores()
    {
        var rules = EntityQueryEnumerator<RevolutionaryRuleComponent>();
        while (rules.MoveNext(out _, out var rule))
        {
            foreach (var store in rule.HeadStores.Values)
            {
                if (Exists(store))
                    yield return store;
            }
        }
    }

    private void AssignHeadStoreOwner(EntityUid head, EntityUid store)
    {
        if (!TryComp<StoreComponent>(store, out var storeComp))
            return;

        if (storeComp.AccountOwner == null && _mind.TryGetMind(head, out var mindId, out _))
            storeComp.AccountOwner = mindId;
    }

    /// <summary>
    /// The head's existing nullspace store, if a revolutionary rule already created one.
    /// </summary>
    private EntityUid? FindHeadStore(EntityUid head)
    {
        var rules = EntityQueryEnumerator<RevolutionaryRuleComponent>();
        while (rules.MoveNext(out _, out var rule))
        {
            if (rule.HeadStores.TryGetValue(head, out var existing) && Exists(existing))
                return existing;
        }

        return null;
    }

    private void AddConversionToHeadStores()
    {
        var currency = new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> { { "Conversion", FixedPoint2.New(1) } };
        foreach (var store in EnumerateHeadStores())
            _store.TryAddCurrency(currency, store);

        // Currency is applied immediately. The popup waits so it does not stack on the Telebond popup.
        var popups = new List<(EntityUid Head, FixedPoint2 Total)>();
        var heads = EntityQueryEnumerator<HeadRevolutionaryComponent>();
        while (heads.MoveNext(out var head, out _))
        {
            var total = FixedPoint2.Zero;
            if (FindHeadStore(head) is { } store && TryComp<StoreComponent>(store, out var storeComp))
                total = storeComp.Balance.GetValueOrDefault("Conversion", FixedPoint2.Zero);

            popups.Add((head, total));
        }

        Timer.Spawn(TimeSpan.FromSeconds(1), () =>
        {
            foreach (var (head, total) in popups)
            {
                if (!Exists(head))
                    continue;

                _popup.PopupEntity(Loc.GetString("ussp-uplink-conversion", ("total", total)), head, head, PopupType.Medium);
            }
        });
    }

    /// <summary>
    /// Blocks re-conversion of already-converted targets.
    /// </summary>
    private bool IsAlreadyRevolutionary(EntityUid target) => HasComp<RevolutionaryComponent>(target) || HasComp<HeadRevolutionaryComponent>(target);

    /// <summary>
    /// Eligible targets are defined by the head revolutionary's lists.
    /// </summary>
    private bool IsEligibleForConversion(EntityUid target, HeadRevolutionaryComponent comp, bool alwaysConvertible)
        => !IsAlreadyRevolutionary(target)
            && _whitelistSystem.CheckBoth(target, comp.Blacklist, alwaysConvertible ? null : comp.Whitelist);

    /// <summary>
    /// Remembers who converted the target and pays the head revolutionary for conversions of targets with a mind.
    /// </summary>
    private void OnConverted(EntityUid headRev, EntityUid target, EntityUid mindId)
    {
        if (!HasComp<HeadRevolutionaryComponent>(headRev))
            return;

        EnsureComp<RevolutionaryConverterComponent>(target).ConverterUid = headRev;

        if (mindId == default)
            return;

        var store = EnsureHeadStore(headRev);
        var currencyToAdd = new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> { { "Telebond", FixedPoint2.New(1) } };
        _store.TryAddCurrency(currencyToAdd, store);

        var finalTelebond = FixedPoint2.Zero;
        if (TryComp<StoreComponent>(store, out var storeComp))
            finalTelebond = storeComp.Balance.GetValueOrDefault("Telebond", FixedPoint2.Zero);

        var converterName = Identity.Name(headRev, EntityManager);
        _popup.PopupEntity(Loc.GetString("ussp-uplink-telebond", ("total", finalTelebond)), headRev, headRev, PopupType.Medium);

        var notified = new HashSet<EntityUid> { headRev };
        if (TryComp<HeadRevolutionaryImplantComponent>(headRev, out var headImplant)
            && headImplant.ImplantUid is { } implant
            && TryComp<SubdermalImplantComponent>(implant, out var implanted)
            && implanted.ImplantedEntity is { } host
            && notified.Add(host))
        {
            _popup.PopupEntity(Loc.GetString("ussp-uplink-telebond-total-for", ("total", finalTelebond), ("name", converterName)),
                host, host, PopupType.Large);
        }

        // Other implants that point at this same store share its balance, so tell their hosts too.
        var remotes = EntityQueryEnumerator<RemoteStoreComponent, USSPUplinkOwnerComponent, SubdermalImplantComponent>();
        while (remotes.MoveNext(out _, out var remote, out var owner, out var subdermal))
        {
            if (remote.Store != store || owner.OwnerUid != headRev)
                continue;

            if (subdermal.ImplantedEntity is not { } implantedEntity || !notified.Add(implantedEntity))
                continue;

            _popup.PopupEntity(Loc.GetString("ussp-uplink-telebond-for", ("name", converterName)),
                implantedEntity, implantedEntity, PopupType.Medium);
        }

        AddConversionToHeadStores();
    }

    private void CheckCommandLoseForAllRules()
    {
        var query = EntityQueryEnumerator<RevolutionaryRuleComponent, GameRuleComponent>();
        while (query.MoveNext(out _, out var ruleComp, out _))
        {
            CheckCommandLose(ruleComp);
        }
    }

    /// <summary>
    /// Checks if all of command is dead, detained, converted or has abandoned the station.
    /// </summary>
    private bool CheckCommandLose(RevolutionaryRuleComponent component)
    {
        var commandList = new List<EntityUid>();

        var heads = AllEntityQuery<CommandStaffComponent>();
        while (heads.MoveNext(out var id, out _))
        {
            commandList.Add(id);
        }

        // check if all command are dead
        var allCommandDead = IsGroupDetainedOrDead(commandList, false, true, true);

        // check if there at least one command member alive, uncuffed, and unconverted that is on the station
        var anyCommandOnStation = !IsGroupDetainedOrDead(commandList, true, true, true);

        // grace period - prevents round instantly ending if all of command leave a grid for just 1 tick
        if (anyCommandOnStation)
            _commandLastTimeOnStation = _timing.CurTime;

        // check if command have abandoned the station
        var allCommandAbandonedStation = !anyCommandOnStation && (_timing.CurTime.Subtract(_commandLastTimeOnStation) > component.CommandOffstationGracePeriod);

        // command loses if they're all dead, detained, or they left the station
        return allCommandDead || allCommandAbandonedStation;
    }

    /// <summary>
    /// Removes various event schedulers from the game rules.
    /// </summary>
    private void RemoveEventSchedulers()
    {
        // Remove BasicStationEventScheduler
        var basicSchedulersQuery = EntityQueryEnumerator<BasicStationEventSchedulerComponent>();
        while (basicSchedulersQuery.MoveNext(out var schedulerId, out _))
        {
            RemComp<BasicStationEventSchedulerComponent>(schedulerId);
        }

        // Remove RampingStationEventScheduler
        var rampingSchedulersQuery = EntityQueryEnumerator<RampingStationEventSchedulerComponent>();
        while (rampingSchedulersQuery.MoveNext(out var schedulerId, out _))
        {
            RemComp<RampingStationEventSchedulerComponent>(schedulerId);
        }
    }

    /// <summary>
    /// Deletes all USSP uplinks and turns supply rifts and SKB implanters to ash when all head revolutionaries are dead.
    /// </summary>
    private void DeleteUplinksTurnItemsToAsh()
    {
        EntityUid uid = default;
        var rules = EntityQueryEnumerator<RevolutionaryRuleComponent>();
        while (rules.MoveNext(out _, out var rule))
        {
            foreach (var store in rule.HeadStores.Values)
            {
                if (Exists(store))
                    QueueDel(store);
            }

            rule.HeadStores.Clear();
        }

        // Find all supply rifts and collect them for deletion
        var riftsToDelete = new List<(EntityUid Entity, EntityCoordinates Coordinates)>();
        var riftQuery = EntityQueryEnumerator<RevSupplyRiftComponent, TransformComponent>();

        while (riftQuery.MoveNext(out var riftId, out _, out var transform))
        {
            riftsToDelete.Add((riftId, transform.Coordinates));
        }

        // Process all supply rifts
        foreach (var (entity, coordinates) in riftsToDelete)
        {
            if (Exists(entity))
            {
                // Spawn ash at the rift's location
                SpawnAtPosition("Ash", coordinates);

                if (uid == default)
                {
                    var xform = Transform(entity);
                    var station = _stationSystem.GetStationInMap(xform.MapID);
                    if (station != null)
                    {
                        uid = station.Value;
                        _chatSystem.DispatchGlobalAnnouncement(
                            Loc.GetString("centcomm-revs-alldead"),
                            Loc.GetString("central-command-sender"), colorOverride: Color.Yellow);
                        _alert.SetLevel(station.Value, "blue", true, true, true);
                        _roundEnd.SetShuttleCallsEnabled(true);
                    }
                }

                // Delete the rift
                QueueDel(entity);
            }
        }

        // Find all SKB implanters and collect them for deletion
        var implantersToDelete = new List<(EntityUid Entity, EntityCoordinates Coordinates)>();
        var implanterQuery = EntityQueryEnumerator<ImplanterComponent, TransformComponent>();

        while (implanterQuery.MoveNext(out var implanterId, out var implanter, out var transform))
        {
            if (implanter.Implant is { } implant && implant == "USSPUplinkImplant")
                implantersToDelete.Add((implanterId, transform.Coordinates));
        }

        // Process all SKB implanters
        foreach (var (entity, coordinates) in implantersToDelete)
        {
            if (Exists(entity))
            {
                // Spawn ash at the implanter's location
                SpawnAtPosition("Ash", coordinates);

                // Delete the implanter
                QueueDel(entity);
            }
        }
    }

    /// <summary>
    /// Determines whether an entity is located on a "main" station grid.
    /// Being on an unlaunched escape pod counts as "being on the main station."
    /// Grids like the Arrivals or Cargo Shuttle are not considered "being on the main station."
    /// </summary>
    /// <param name="entity">Entity to be evaluated.</param>
    /// <returns>True if entity is on the main station grid, false otherwise.</returns>
    private bool IsOnMainStation(EntityUid entity)
    {
        // get transform data. used at the end to check if the entity is actually *on* the station grid
        var xform = EntityManager.GetComponentOrNull<TransformComponent>(entity);
        if(xform == null || xform.GridUid == null)
            return false;

        var grid = xform.GridUid.Value;

        // special case: unlaunched (docked) escape pods are still "part of the main station"
        // escape pods lose their EscapePodComponent when they are launched, so this check will fail on launched escape pods
        if (HasComp<EscapePodComponent>(grid))
        {
            return true;
        }

        // check that some station actually owns this entity
        var station = _stationSystem.GetOwningStation(entity);

        if(station is not { } stationUid)
            return false;

        // station data contains all of the station grids
        var stationData = EntityManager.GetComponentOrNull<StationDataComponent>(stationUid);
        if(stationData == null)
            return false;

        // main station grid check. if main grids is (somehow) empty, fallback to any grid in station data
        var grids = stationData.MainGrids.Count > 0
            ? stationData.MainGrids
            : stationData.Grids;

        // finally, check if the entity is on the main grid
        return grids.Contains(grid);
    }
}
