using System.Numerics;
using Content.Server.Administration.Logs;
using Content.Server.Explosion.EntitySystems;
using Content.Shared._Starlight.Blackstar;
using Content.Shared.ActionBlocker;
using Content.Shared.Database;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Parallax.Biomes;
using Content.Shared.Popups;
using Robust.Server.GameStates;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.Blackstar;

public sealed partial class BlackstarAirstrikeSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private BlackstarTargetingSystem _targeting = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private PvsOverrideSystem _pvs = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    [Dependency] private EntityQuery<BiomeComponent> _biomeQuery = default!;
    [Dependency] private EntityQuery<BlackstarRunComponent> _runQuery = default!;

    public override void Initialize()
    {
        base.Initialize();

        InitializeFlareMap();
        Subs.BuiEvents<BlackstarSupportRadioComponent>(ConfirmKey, subs =>
        {
            subs.Event<BlackstarConfirmMessage>(OnConfirm);
            subs.Event<BoundUIClosedEvent>(OnConfirmationClosed);
        });
    }

    private bool CanOperate(EntityUid user, EntityUid device)
        => _hands.IsHolding(user, device) && _blocker.CanInteract(user, device)
            && _blocker.CanUseHeldEntity(user, device) && !_containers.IsEntityOrParentInContainer(user);

    private EntityUid? GetPlanet(EntityUid user)
    {
        var xform = Transform(user);
        return xform.MapUid is { } planet && xform.GridUid == planet && _biomeQuery.HasComp(planet)
            ? planet
            : null;
    }

    private bool HasCapacity(MapId map, int limit)
    {
        var active = 0;
        var query = EntityQueryEnumerator<BlackstarAirstrikeComponent, TransformComponent>();
        while (query.MoveNext(out var other, out var xform))
        {
            if (other.Resolved || xform.MapID != map)
                continue;

            active++;
            limit = Math.Min(limit, other.MaxConcurrent);
        }

        return active < limit;
    }

    private bool TryLaunch(EntityUid user, EntityUid source, EntityUid planet,
        EntProtoId<BlackstarAirstrikeComponent> mission, BlackstarTarget target, Vector2? heading, EntityUid? flare = null)
    {
        var prototype = _prototypes.Index<EntityPrototype>(mission);
        if (!prototype.TryComp(out BlackstarAirstrikeComponent? profile, _factory))
            return false;

        if (!HasCapacity(target.Impact.MapId, profile.MaxConcurrent))
        {
            _popup.PopupEntity(Loc.GetString("blackstar-radio-busy"), user, user);
            return false;
        }

        Vector2?[]? bombs = null;
        if (prototype.TryComp(out BlackstarRunComponent? run, _factory))
        {
            if (heading == null || !_targeting.ValidRun(planet, target.Mark, heading.Value, run))
            {
                _popup.PopupEntity(Loc.GetString("blackstar-run-outside"), user, user);
                return false;
            }

            target = new BlackstarTarget(target.Mark, target.Mark, heading.Value);
            bombs = PlanBombs(planet, target, run);
            if (!Array.Exists(bombs, offset => offset.HasValue))
            {
                _popup.PopupEntity(Loc.GetString("blackstar-run-covered"), user, user);
                return false;
            }
        }

        if (flare is { } marker)
        {
            // Spend the signal immediately but keep its green smoke visible through the warning.
            RemComp<BlackstarFlareMarkerComponent>(marker);
            EnsureComp<TimedDespawnComponent>(marker).Lifetime = (float) profile.Warning.TotalSeconds;
        }
        else if (!TrySpendRadioCharge(source))
        {
            return false;
        }

        var uid = Spawn(mission, target.Impact);
        var strike = Comp<BlackstarAirstrikeComponent>(uid);
        strike.Heading = target.Heading;
        strike.ImpactTime = _timing.CurTime + strike.Warning;
        Dirty(uid, strike);

        if (bombs != null)
        {
            var pass = _runQuery.GetComponent(uid);
            pass.BombOffsets = bombs;
            Dirty(uid, pass);
        }

        if (_spotterQuery.TryComp(user, out var spotter) && spotter.Radio == source)
        {
            var watch = TimeSpan.FromSeconds(2);
            if (run != null)
                watch += BlackstarTargetingSystem.RunDelay(strike, run, run.Count - 1);
            spotter.WatchUntil = strike.ImpactTime + watch;
        }

        _popup.PopupEntity(Loc.GetString("blackstar-radio-accepted", ("seconds", strike.Warning.TotalSeconds)), user, user);
        WarnObservers(uid, strike, run);
        _adminLog.Add(LogType.Action, LogImpact.High,
            $"{ToPrettyString(user):user} called {ToPrettyString(uid)} with {ToPrettyString(source)} on {target.Impact.MapId} at {target.Mark:coordinates}, locked impact {target.Impact:coordinates}, heading {target.Heading}.");
        return true;
    }

    private void WarnObservers(EntityUid uid, BlackstarAirstrikeComponent flight, BlackstarRunComponent? run)
    {
        var warning = Loc.GetString(flight.WarningMessage, ("seconds", flight.Warning.TotalSeconds));
        var center = _transform.GetMapCoordinates(uid);
        var range = run == null ? flight.Radius + 10 : BlackstarTargetingSystem.FootprintLength(run) / 2 + 8;
        var observers = Filter.Empty().AddInRange(center, range);
        // The middle of a long pass can be outside an observer's view of one end.
        if (run != null)
            _pvs.AddSessionOverrides(uid, observers);

        foreach (var session in observers.Recipients)
        {
            if (session.AttachedEntity is { } listener)
                _popup.PopupEntity(warning, listener, listener, PopupType.LargeCaution);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        UpdateSpotters();
        UpdateFlareMaps();

        var query = EntityQueryEnumerator<BlackstarAirstrikeComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var strike, out var xform))
        {
            // A directly spawned flight has never been authorized.
            if (strike.Heading == default)
            {
                QueueDel(uid);
                continue;
            }

            if (_timing.CurTime < strike.ImpactTime)
                continue;

            if (_runQuery.TryComp(uid, out var run))
            {
                UpdateRun(uid, strike, run, xform);
                continue;
            }

            if (!strike.Resolved)
            {
                strike.Resolved = true;
                var point = _transform.GetMapCoordinates(uid, xform);
                if (xform.MapUid is { } planet && _targeting.CanImpact(planet, point))
                {
                    Explode(uid, strike, point);
                    _adminLog.Add(LogType.Explosion, LogImpact.High, $"{ToPrettyString(uid)} impacted at {point:coordinates}.");
                }
                else
                {
                    _popup.PopupCoordinates(Loc.GetString("blackstar-airstrike-abort"), xform.Coordinates, PopupType.Medium);
                    _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(uid)} aborted at {point:coordinates}. The impact tile was obstructed.");
                }
            }

            if (_timing.CurTime >= BlackstarTargetingSystem.OverheadTime(strike) + strike.DepartureTime)
                QueueDel(uid);
        }
    }

    private void Explode(EntityUid uid, BlackstarAirstrikeComponent flight, MapCoordinates point)
    {
        var intensity = _explosion.RadiusToIntensity(flight.Radius, flight.Slope, flight.MaxIntensity);
        _explosion.QueueExplosion(point, flight.Explosion, intensity, flight.Slope, flight.MaxIntensity,
            uid, flight.TileBreakScale, flight.MaxTileBreak, canCreateVacuum: false);
        _recentImpacts.Enqueue((point.MapId, new BlackstarMapImpact(point.Position, flight.Radius, _timing.CurTime)));
        if (!_runQuery.HasComp(uid))
            _nextScan = TimeSpan.Zero;
    }
}
