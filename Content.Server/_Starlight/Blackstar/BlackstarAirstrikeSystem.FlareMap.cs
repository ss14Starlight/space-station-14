using System.Linq;
using System.Numerics;
using Content.Server._Starlight.TacticalVisor;
using Content.Shared._Starlight.Blackstar;
using Content.Shared._Starlight.Light.Components;
using Content.Shared._Starlight.TacticalVisor;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Physics;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.Throwing;
using Content.Shared.UserInterface;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Blackstar;

public sealed partial class BlackstarAirstrikeSystem
{
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private TacticalVisorLinkSystem _visors = default!;
    [Dependency] private EntityQuery<PhysicsComponent> _physics = default!;
    [Dependency] private EntityQuery<MobStateComponent> _mobs = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private PowerCellSystem _cells = default!;
    [Dependency] private EntityQuery<ExpendableLightComponent> _lights = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private EntityQuery<BlackstarFlareMarkerComponent> _markerQuery = default!;
    [Dependency] private EntityQuery<ThrownItemComponent> _thrownQuery = default!;

    private const BlackstarFlareMapUiKey FlareKey = BlackstarFlareMapUiKey.Key;
    private const float ScanRadius = 9f;
    private const int MaxStructures = 1024;
    private readonly Queue<(MapId Map, BlackstarMapImpact Impact)> _recentImpacts = new();
    private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(1);
    private TimeSpan _nextScan;

    private void InitializeFlareMap()
    {
        Subs.BuiEvents<BlackstarFlareMapComponent>(FlareKey, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnFlareMapOpened);
            subs.Event<BoundUIClosedEvent>(OnFlareMapClosed);
            subs.Event<BlackstarFlareStrikeMessage>(OnFlareStrike);
        });
    }

    private void OnFlareMapOpened(Entity<BlackstarFlareMapComponent> console, ref BoundUIOpenedEvent args)
    {
        _audio.PlayGlobal(console.Comp.OpenSound, args.Actor);
        ScanFlares(console.Owner, console.Comp);
    }

    private void OnFlareMapClosed(Entity<BlackstarFlareMapComponent> console, ref BoundUIClosedEvent args)
        => _ui.SetUiState(console.Owner, FlareKey, null);

    private void UpdateFlareMaps(bool force = false)
    {
        if (!force && _timing.CurTime < _nextScan)
            return;

        _nextScan = _timing.CurTime + ScanInterval;
        while (_recentImpacts.TryPeek(out var oldest) && _timing.CurTime >= oldest.Impact.Time + BlackstarMapImpact.Duration)
            _recentImpacts.Dequeue();

        var maps = EntityQueryEnumerator<BlackstarFlareMapComponent, UserInterfaceComponent>();
        while (maps.MoveNext(out var uid, out var terminal, out var ui))
        {
            if (!_ui.IsUiOpen((uid, ui), FlareKey))
                continue;

            ScanFlares(uid, terminal);
        }
    }

    private bool TryLocateFlare(EntityUid uid, TransformComponent xform, EntityUid planet, out MapCoordinates point)
    {
        point = default;
        if (xform.ParentUid != planet || TerminatingOrDeleted(uid) || EntityManager.IsQueuedForDeletion(uid))
            return false;

        if (_lights.TryComp(uid, out var light))
        {
            if (!light.Activated || _thrownQuery.HasComp(uid))
                return false;
        }
        else if (!xform.Anchored)
            return false;

        point = _transform.GetMapCoordinates(uid, xform);
        return _targeting.CanImpact(planet, point);
    }

    private void ScanFlares(EntityUid console, BlackstarFlareMapComponent terminal)
    {
        var planet = GetPlanet(console);
        var world = GetNetEntity(planet);
        var origin = _transform.GetMapCoordinates(console).Position;
        var reports = new List<TacticalVisorReport>();
        var online = planet != null && _visors.CollectReports(console, reports);
        var support = new BlackstarSupportStatus(terminal.MoabsRemaining, terminal.CarpetsRemaining,
            terminal.PrecisionReadyAt, terminal.MoabReadyAt);
        var scan = new BlackstarFlareMapState(world, origin, online, reports, support);
        if (planet is { } map)
        {
            var query = EntityQueryEnumerator<BlackstarFlareMarkerComponent, TransformComponent>();
            while (query.MoveNext(out var uid, out _, out var xform))
            {
                if (TryLocateFlare(uid, xform, map, out var point))
                    scan.Markers.Add(new BlackstarFlareContact(GetNetEntity(uid), point.Position));
            }

            ScanSurroundings(map, scan);
        }

        if (_ui.TryGetUiState<BlackstarFlareMapState>(console, FlareKey, out var last)
            && last.Planet == world && last.Origin == origin && last.VisrOnline == online && last.Support == support
            && last.Markers.SequenceEqual(scan.Markers) && last.Visors.SequenceEqual(reports)
            && last.Impacts.SequenceEqual(scan.Impacts) && last.Structures.SequenceEqual(scan.Structures))
            return;

        _ui.SetUiState(console, FlareKey, scan);
    }

    private void ScanSurroundings(EntityUid planet, BlackstarFlareMapState scan)
    {
        var map = Transform(planet).MapID;
        var nearby = new HashSet<EntityUid>();
        void Observe(Vector2 center, float radius = ScanRadius)
            => _lookup.GetEntitiesInRange(map, center, radius, nearby, LookupFlags.Static);

        foreach (var (world, impact) in _recentImpacts)
        {
            if (world != map || _timing.CurTime >= impact.Time + BlackstarMapImpact.Duration)
                continue;

            scan.Impacts.Add(impact);
            Observe(impact.Position, Math.Max(ScanRadius, impact.Radius));
        }

        // Keep the target area visible between spending a signal and impact.
        var flights = EntityQueryEnumerator<BlackstarAirstrikeComponent, TransformComponent>();
        while (flights.MoveNext(out var uid, out var flight, out var xform))
        {
            if (!flight.Resolved && flight.Heading != default && xform.MapUid == planet)
                Observe(_transform.GetMapCoordinates(uid, xform).Position, Math.Max(ScanRadius, flight.Radius));
        }

        foreach (var marker in scan.Markers)
            Observe(marker.Position);
        foreach (var visor in scan.Visors)
            Observe(visor.Position);
        Observe(scan.Origin);

        // Only report the footprint of anchored obstacles, never entities or their contents.
        foreach (var uid in nearby)
        {
            if (_mobs.HasComp(uid) || !_physics.TryComp(uid, out var body) || !body.CanCollide
                || (body.CollisionLayer & (int) CollisionGroup.MobMask) == 0)
                continue;

            var xform = Transform(uid);
            if (!xform.Anchored || xform.ParentUid != planet)
                continue;

            var solid = (body.CollisionLayer & (int) (CollisionGroup.Impassable | CollisionGroup.InteractImpassable)) != 0;
            scan.Structures.Add(new BlackstarMapStructure(_transform.GetMapCoordinates(uid, xform).Position, solid));
            if (scan.Structures.Count >= MaxStructures)
                break;
        }
    }

    private bool CanUseOverwatch(EntityUid user, EntityUid terminal)
        => HasComp<ActivatableUIRequiresPowerCellComponent>(terminal)
            ? CanOperate(user, terminal) && _cells.HasActivatableCharge(terminal)
            : _power.IsPowered(terminal) && _blocker.CanInteract(user, terminal)
                && _interaction.InRangeUnobstructed(user, terminal);

    private void OnFlareStrike(Entity<BlackstarFlareMapComponent> console, ref BlackstarFlareStrikeMessage args)
    {
        var user = args.Actor;
        if (!_ui.IsUiOpen(console.Owner, FlareKey, user))
            return;

        if (!CanUseOverwatch(user, console.Owner) || GetPlanet(console.Owner) is not { } planet)
            return;

        // Treat the contact as a stale-selection check. Only the live entity determines the target.
        if (!_ui.TryGetUiState<BlackstarFlareMapState>(console.Owner, FlareKey, out var scan)
            || scan.Planet != GetNetEntity(planet) || !scan.Markers.Contains(args.Marker)
            || !TryGetEntity(args.Marker.Id, out var marker) || !_markerQuery.HasComp(marker)
            || !TryLocateFlare(marker.Value, Transform(marker.Value), planet, out var point)
            || point.Position != args.Marker.Position)
        {
            _popup.PopupEntity(Loc.GetString("blackstar-flare-lost"), user, user);
            ScanFlares(console.Owner, console.Comp);
            return;
        }

        var terminal = console.Comp;
        var now = _timing.CurTime;
        EntProtoId<BlackstarAirstrikeComponent> mission;
        switch (args.Kind)
        {
            case BlackstarStrikeKind.Moab when terminal.MoabsRemaining <= 0:
            case BlackstarStrikeKind.Carpet when terminal.CarpetsRemaining <= 0:
                _popup.PopupEntity(Loc.GetString("blackstar-flare-unavailable"), user, user);
                return;
            case BlackstarStrikeKind.Precision when now < terminal.PrecisionReadyAt:
            case BlackstarStrikeKind.Moab when now < terminal.MoabReadyAt:
                _popup.PopupEntity(Loc.GetString("blackstar-flare-cooldown"), user, user);
                return;
            case BlackstarStrikeKind.Precision:
                mission = terminal.Precision;
                break;
            case BlackstarStrikeKind.Moab:
                mission = terminal.Moab;
                break;
            case BlackstarStrikeKind.Carpet:
                mission = terminal.Carpet;
                break;
            default:
                return;
        }

        var target = new BlackstarTarget(point, point, terminal.Approach.ToVec());
        if (!TryLaunch(user, console.Owner, planet, mission, target, target.Heading, flare: marker))
            return;

        // A rejected request must leave both the signal and the terminal's allocation intact.
        switch (args.Kind)
        {
            case BlackstarStrikeKind.Precision:
                terminal.PrecisionReadyAt = now + terminal.PrecisionCooldown;
                break;
            case BlackstarStrikeKind.Moab:
                terminal.MoabsRemaining--;
                terminal.MoabReadyAt = now + terminal.MoabCooldown;
                break;
            case BlackstarStrikeKind.Carpet:
                terminal.CarpetsRemaining--;
                break;
        }

        _audio.PlayPvs(terminal.AcknowledgeSound, console.Owner);
        UpdateFlareMaps(force: true);
    }
}
