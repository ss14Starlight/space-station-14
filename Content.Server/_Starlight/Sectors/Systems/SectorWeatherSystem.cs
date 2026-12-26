using System.Linq;
using Content.Server._Starlight.Sectors.Components;
using Content.Server._Starlight.Sectors.Events;
using Content.Server.Administration.Logs;
using Content.Server.GameTicking;
using Content.Shared._Starlight.Sectors.Events;
using Content.Shared._Starlight.Sectors.Prototypes;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared._Starlight.Sectors;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Log;

namespace Content.Server._Starlight.Sectors.Systems;

/// <summary>
/// Tracks active sector weather events and broadcasts changes for UI systems.
/// </summary>
public sealed partial class SectorWeatherSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private GameTicker _gameTicker = default!;
    [Dependency] private SharedMapSystem _mapSystem = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;

    private readonly Dictionary<MapId, Dictionary<SpaceSector, string>> _activeWeather = new();

    public override void Initialize()
    {
        base.Initialize();
        _players.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _players.PlayerStatusChanged -= OnPlayerStatusChanged;

        foreach (var mapId in _activeWeather.Keys.ToArray())
            RaiseNetworkEvent(new SectorWeatherStateUpdateEvent(mapId, new Dictionary<SpaceSector, string>()));

        _activeWeather.Clear();
    }

    public Dictionary<SpaceSector, string> GetWeatherSnapshot()
        => GetWeatherSnapshot(_gameTicker.DefaultMap);

    public Dictionary<SpaceSector, string> GetWeatherSnapshot(MapId mapId)
    {
        return _activeWeather.TryGetValue(mapId, out var weather)
            ? new Dictionary<SpaceSector, string>(weather)
            : new Dictionary<SpaceSector, string>();
    }

    public Dictionary<SpaceSector, string> GetHazardWeatherSnapshot(MapId mapId)
    {
        var snapshot = new Dictionary<SpaceSector, string>();

        foreach (var (sector, weatherId) in GetWeatherSnapshot(mapId))
        {
            if (!_prototypes.TryIndex<SectorWeatherPrototype>(weatherId, out var weather))
                continue;

            if (weather.Hazard)
                snapshot[sector] = weatherId;
        }

        return snapshot;
    }

    public bool TrySetWeather(SpaceSector sector, string weatherId)
        => TrySetWeather(_gameTicker.DefaultMap, sector, weatherId);

    public bool TrySetWeather(MapId mapId, SpaceSector sector, string weatherId)
    {
        if (mapId == MapId.Nullspace ||
            !_mapSystem.MapExists(mapId) ||
            !_prototypes.HasIndex<SectorWeatherPrototype>(weatherId))
        {
            return false;
        }

        GetOrCreateWeatherMap(mapId)[sector] = weatherId;
        SetSectorWeatherCvar(mapId, sector, weatherId);
        SyncMapPersistenceState(mapId);
        RaiseLocalEvent(new SectorWeatherChangedEvent(mapId, sector, weatherId));
        BroadcastWeatherState(mapId);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"Sector weather event '{weatherId}' set for sector {sector} on map {mapId}.");
        return true;
    }

    public bool ClearWeather(SpaceSector sector)
        => ClearWeather(_gameTicker.DefaultMap, sector);

    public bool ClearWeather(MapId mapId, SpaceSector sector)
    {
        if (!_activeWeather.TryGetValue(mapId, out var weather) ||
            !weather.Remove(sector, out var clearedId))
        {
            return false;
        }

        SetSectorWeatherCvar(mapId, sector, string.Empty);
        SyncMapPersistenceState(mapId);
        RaiseLocalEvent(new SectorWeatherChangedEvent(mapId, sector, null));
        BroadcastWeatherState(mapId);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"Sector weather event '{clearedId}' cleared from sector {sector} on map {mapId}.");
        return true;
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus != SessionStatus.Connected)
            return;

        foreach (var mapId in _activeWeather.Keys)
            RaiseNetworkEvent(new SectorWeatherStateUpdateEvent(mapId, GetWeatherSnapshot(mapId)), args.Session.Channel);
    }

    private void BroadcastWeatherState(MapId mapId)
        => RaiseNetworkEvent(new SectorWeatherStateUpdateEvent(mapId, GetWeatherSnapshot(mapId)));

    [SubscribeLocalEvent]
    private void OnGameRunLevelChanged(GameRunLevelChangedEvent args)
    {
        if (args.New != GameRunLevel.InRound)
            return;

        ApplyPersistedWeatherFromLoadedMaps();

        var stationMap = _gameTicker.DefaultMap;
        if (stationMap == MapId.Nullspace || !_mapSystem.MapExists(stationMap) ||
            GetWeatherSnapshot(stationMap).Count > 0)
        {
            return;
        }

        RestoreWeatherFromCvars(stationMap);
    }

    [SubscribeLocalEvent]
    private void OnPersistenceMapInit(Entity<SectorWeatherPersistenceComponent> ent, ref MapInitEvent args)
    {
        if (!TryComp<MapComponent>(ent.Owner, out var mapComponent) || mapComponent == null)
            return;

        var mapId = mapComponent.MapId;
        if (mapId == MapId.Nullspace)
            return;

        if (!ent.Comp.MapScoped && mapId != _gameTicker.DefaultMap)
        {
            ent.Comp.ActiveWeather.Clear();
            ent.Comp.MapScoped = true;
            ApplyPersistedWeatherSnapshot(mapId, ent.Comp.ActiveWeather);
            return;
        }

        if (!ent.Comp.MapScoped && ent.Comp.ActiveWeather.Count == 0)
        {
            ent.Comp.MapScoped = true;
            _activeWeather[mapId] = new Dictionary<SpaceSector, string>();
            BroadcastWeatherState(mapId);
            RestoreWeatherFromCvars(mapId);
            return;
        }

        ent.Comp.MapScoped = true;
        ApplyPersistedWeatherSnapshot(mapId, ent.Comp.ActiveWeather);
    }

    private void RestoreWeatherFromCvars(MapId mapId)
    {
        var weatherMap = new Dictionary<SpaceSector, string>();

        foreach (var sector in Enum.GetValues<SpaceSector>())
        {
            var weatherId = _cfg.GetCVar(GetSectorWeatherCvar(sector));
            if (string.IsNullOrWhiteSpace(weatherId))
                continue;

            if (!_prototypes.HasIndex<SectorWeatherPrototype>(weatherId))
            {
                Logger.WarningS("sector-weather", $"Ignoring invalid persisted weather '{weatherId}' for sector {sector}.");
                SetSectorWeatherCvar(mapId, sector, string.Empty);
                continue;
            }

            weatherMap[sector] = weatherId;
        }

        if (weatherMap.Count == 0)
            return;

        _activeWeather[mapId] = weatherMap;
        foreach (var (sector, weatherId) in weatherMap)
        {
            SetSectorWeatherCvar(mapId, sector, weatherId);
            RaiseLocalEvent(new SectorWeatherChangedEvent(mapId, sector, weatherId));
        }

        SyncMapPersistenceState(mapId);
        BroadcastWeatherState(mapId);
    }

    private void ApplyPersistedWeatherFromLoadedMaps()
    {
        var query = EntityQueryEnumerator<SectorWeatherPersistenceComponent, MapComponent>();
        while (query.MoveNext(out _, out var persistence, out var map))
        {
            var mapId = map.MapId;
            if (mapId == MapId.Nullspace)
                continue;

            if (!persistence.MapScoped && mapId != _gameTicker.DefaultMap)
            {
                persistence.ActiveWeather.Clear();
                persistence.MapScoped = true;
                ApplyPersistedWeatherSnapshot(mapId, persistence.ActiveWeather);
                continue;
            }

            if (!persistence.MapScoped && persistence.ActiveWeather.Count == 0)
            {
                persistence.MapScoped = true;
                _activeWeather[mapId] = new Dictionary<SpaceSector, string>();
                BroadcastWeatherState(mapId);
                RestoreWeatherFromCvars(mapId);
                continue;
            }

            persistence.MapScoped = true;
            ApplyPersistedWeatherSnapshot(mapId, persistence.ActiveWeather);
        }
    }

    private void ApplyPersistedWeatherSnapshot(MapId mapId, Dictionary<SpaceSector, string> snapshot)
    {
        var previousWeather = GetWeatherSnapshot(mapId);
        var restoredWeather = new Dictionary<SpaceSector, string>();

        foreach (var sector in Enum.GetValues<SpaceSector>())
        {
            if (!snapshot.TryGetValue(sector, out var weatherId) || string.IsNullOrWhiteSpace(weatherId))
                continue;

            if (!_prototypes.HasIndex<SectorWeatherPrototype>(weatherId))
            {
                Logger.WarningS("sector-weather", $"Ignoring invalid persisted weather '{weatherId}' for sector {sector}.");
                continue;
            }

            restoredWeather[sector] = weatherId;
        }

        _activeWeather[mapId] = restoredWeather;

        foreach (var sector in Enum.GetValues<SpaceSector>())
        {
            var weatherId = restoredWeather.GetValueOrDefault(sector);
            SetSectorWeatherCvar(mapId, sector, weatherId ?? string.Empty);

            if (previousWeather.GetValueOrDefault(sector) != weatherId)
                RaiseLocalEvent(new SectorWeatherChangedEvent(mapId, sector, weatherId));
        }

        SyncMapPersistenceState(mapId);
        BroadcastWeatherState(mapId);
    }

    private void SyncMapPersistenceState(MapId mapId)
    {
        if (mapId == MapId.Nullspace || !_mapSystem.MapExists(mapId))
            return;

        var mapUid = _mapSystem.GetMapOrInvalid(mapId);
        var persistence = EnsureComp<SectorWeatherPersistenceComponent>(mapUid);
        persistence.MapScoped = true;
        persistence.ActiveWeather = GetWeatherSnapshot(mapId);
    }

    private Dictionary<SpaceSector, string> GetOrCreateWeatherMap(MapId mapId)
    {
        if (!_activeWeather.TryGetValue(mapId, out var weather))
            _activeWeather[mapId] = weather = new Dictionary<SpaceSector, string>();

        return weather;
    }

    private void SetSectorWeatherCvar(MapId mapId, SpaceSector sector, string weatherId)
    {
        if (mapId != _gameTicker.DefaultMap)
            return;

        _cfg.SetCVar(GetSectorWeatherCvar(sector), weatherId);
    }

    private static CVarDef<string> GetSectorWeatherCvar(SpaceSector sector)
    {
        return sector switch
        {
            SpaceSector.Center => CCVars.SectorWeatherCenter,
            SpaceSector.North => CCVars.SectorWeatherNorth,
            SpaceSector.NorthEast => CCVars.SectorWeatherNorthEast,
            SpaceSector.East => CCVars.SectorWeatherEast,
            SpaceSector.SouthEast => CCVars.SectorWeatherSouthEast,
            SpaceSector.South => CCVars.SectorWeatherSouth,
            SpaceSector.SouthWest => CCVars.SectorWeatherSouthWest,
            SpaceSector.West => CCVars.SectorWeatherWest,
            SpaceSector.NorthWest => CCVars.SectorWeatherNorthWest,
            _ => throw new ArgumentOutOfRangeException(nameof(sector), sector, null),
        };
    }
}
