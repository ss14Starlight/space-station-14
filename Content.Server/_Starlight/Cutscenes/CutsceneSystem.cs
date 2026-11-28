using Content.Server.Administration.Logs;
using Content.Server.GameTicking;
using Content.Server.GameTicking.Rules;
using Content.Server.Nuke;
using Content.Server.RoundEnd;
using Content.Server.Shuttles.Components;
using Content.Server.Station.Components;
using Content.Server.Station.Systems;
using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.Cutscenes;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.Cutscenes;

public sealed partial class CutsceneSystem : SharedCutsceneSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private RoundEndSystem _roundEnd = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private ISharedPlayerManager _players = default!;

    private static readonly ProtoId<CutscenePrototype> _nukeStationDestroyed = "NukeStationDestroyed";
    private static readonly ProtoId<CutscenePrototype> _nukeStationMissed = "NukeStationMissed";

    private (GameTick Tick, bool HitStation)? _lastNuke;

    private ProtoId<CutscenePrototype>? _queued;
    private TimeSpan _queuedStart;

    private ProtoId<CutscenePrototype>? _active;
    private TimeSpan _activeStart;
    private TimeSpan _activeEnd;

    private bool _roundEndDeferred;
    private TimeSpan? _deferredCountdown;
    private bool _endingRound;

    /// <summary>
    /// True while a cutscene is waiting to start or is on screen.
    /// </summary>
    public bool IsPlaying => _active != null || _queued != null;

    public override void Initialize()
    {
        base.Initialize();
        _players.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _players.PlayerStatusChanged -= OnPlayerStatusChanged;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (_queued is { } queued && now >= _queuedStart)
        {
            _queued = null;
            Play(queued);
        }

        if (_active != null && now >= _activeEnd)
            Finish();
    }

    /// <summary>
    /// Starts a cutscene for everyone right away, replacing the current one.
    /// </summary>
    public bool Play(ProtoId<CutscenePrototype> id)
    {
        if (!_proto.TryIndex(id, out var cutscene))
            return false;

        if (_active != null)
            StopActive();

        var duration = GetDuration(cutscene) + TimeSpan.FromSeconds(_cfg.GetCVar(StarlightCCVars.CutsceneEndHold));
        _active = id;
        _activeStart = _timing.CurTime;
        _activeEnd = _activeStart + duration;

        var query = EntityQueryEnumerator<ActorComponent>();
        while (query.MoveNext(out var uid, out _))
            EnsureComp<CutsceneFrozenComponent>(uid);

        RaiseNetworkEvent(new PlayCutsceneEvent(id, _activeStart, duration), Filter.Broadcast());
        _adminLog.Add(LogType.EventStarted, LogImpact.Medium, $"Cutscene {id} started, it will last {duration.TotalSeconds:F1} seconds.");
        return true;
    }

    /// <summary>
    /// Ends the current or queued cutscene early. A round end waiting for it happens right away.
    /// </summary>
    public bool Stop()
    {
        if (!IsPlaying)
            return false;

        _queued = null;
        Finish();
        return true;
    }

    /// <summary>
    /// Called by <see cref="RoundEndSystem.EndRound"/>. If the round is being ended by a nuke that went off this tick,
    /// queues the matching cutscene and ends the round once it's over.
    /// </summary>
    /// <returns>True if the round end was taken over and must not happen now.</returns>
    public bool TryDeferRoundEnd(TimeSpan? countdown)
    {
        if (_endingRound)
            return false;

        // Anything else trying to end the round during the cutscene waits for it too.
        if (_roundEndDeferred)
            return true;

        if (_lastNuke is not { } nuke || nuke.Tick != _timing.CurTick)
            return false;

        _lastNuke = null;
        var id = nuke.HitStation ? _nukeStationDestroyed : _nukeStationMissed;
        if (!_proto.HasIndex(id))
            return false;

        _roundEndDeferred = true;
        _deferredCountdown = countdown;
        _queued = id;
        _queuedStart = _timing.CurTime + TimeSpan.FromSeconds(_cfg.GetCVar(StarlightCCVars.CutsceneNukeDelay));
        return true;
    }

    private void Finish()
    {
        StopActive();

        if (!_roundEndDeferred)
            return;

        _roundEndDeferred = false;
        _endingRound = true;
        try
        {
            _roundEnd.EndRound(_deferredCountdown);
        }
        finally
        {
            _endingRound = false;
            _deferredCountdown = null;
        }
    }

    private void StopActive()
    {
        if (_active == null)
            return;

        _active = null;

        var query = EntityQueryEnumerator<CutsceneFrozenComponent>();
        while (query.MoveNext(out var uid, out _))
            RemCompDeferred<CutsceneFrozenComponent>(uid);

        RaiseNetworkEvent(new StopCutsceneEvent(), Filter.Broadcast());
    }

    /// <summary>
    /// Has to run before the systems that end the round on detonation, so the deferral knows what happened.
    /// </summary>
    [SubscribeLocalEvent(before: new[] { typeof(GameTicker), typeof(NukeopsRuleSystem) })]
    private void OnNukeExploded(NukeExplodedEvent ev)
        => _lastNuke = (_timing.CurTick, IsCrewStationGrid(ev.OwningStation));

    private bool IsCrewStationGrid(EntityUid? grid)
    {
        if (grid == null || _station.GetOwningStation(grid.Value) is not { } station)
            return false;

        var centcomm = EntityQueryEnumerator<StationCentcommComponent>();
        while (centcomm.MoveNext(out var comp))
        {
            if (comp.Entity is { } ccGrid && (ccGrid == grid || _station.GetOwningStation(ccGrid) == station))
                return false;
        }

        return HasComp<StationJobsComponent>(station);
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus != SessionStatus.InGame || _active is not { } active)
            return;

        RaiseNetworkEvent(new PlayCutsceneEvent(active, _activeStart, _activeEnd - _activeStart), args.Session);
    }

    [SubscribeLocalEvent]
    private void OnPlayerAttached(PlayerAttachedEvent ev)
    {
        if (_active != null)
            EnsureComp<CutsceneFrozenComponent>(ev.Entity);
    }

    [SubscribeLocalEvent]
    private void OnRoundCleanup(RoundRestartCleanupEvent ev)
    {
        if (_active != null)
            RaiseNetworkEvent(new StopCutsceneEvent(), Filter.Broadcast());

        _active = null;
        _queued = null;
        _lastNuke = null;
        _roundEndDeferred = false;
        _deferredCountdown = null;
    }
}
