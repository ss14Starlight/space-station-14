using Content.Server._Starlight.Shuttles.Components;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Server.Salvage.Expeditions;
using Content.Server.Station.Events;
using Content.Server.Station.Systems;
using Content.Shared._Starlight.Shuttles;
using Content.Shared._Starlight.Shuttles.BUIStates;
using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Shuttles.Components;
using Content.Shared.Station.Components;
using Robust.Server.Player;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Random;

namespace Content.Server._Starlight.Shuttles.Systems;

public sealed partial class SectorCoordinateSystem : EntitySystem
{
    private const float DefaultGeneratedTravelTime = 60f;
    private static readonly TimeSpan _emptyMapCleanupInterval = TimeSpan.FromSeconds(10);

    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private EntityUid? _stationMap;
    private TimeSpan _nextEmptyMapCleanup;

    [SubscribeLocalEvent]
    private void OnMapCreated(MapCreatedEvent ev)
    {
        if (!HasComp<MapComponent>(ev.Uid) || HasComp<SectorMapLocationComponent>(ev.Uid))
            return;

        AssignMapAtTravelTime(ev.Uid, DefaultGeneratedTravelTime);
    }

    [SubscribeLocalEvent]
    private void OnMapRemoved(MapRemovedEvent ev)
    {
        if (_stationMap == ev.Uid)
            _stationMap = null;

        var destinations = AllEntityQuery<SectorMapDestinationComponent>();
        while (destinations.MoveNext(out _, out var destination))
            if (destination.GeneratedMap == ev.Uid)
                destination.GeneratedMap = null;

        var coordinateDisks = AllEntityQuery<CentralCommandCoordinateDiskComponent, ShuttleDestinationCoordinatesComponent>();
        while (coordinateDisks.MoveNext(out var diskUid, out _, out var coordinates))
        {
            if (coordinates.Destination != ev.Uid)
                continue;

            coordinates.Destination = null;
            Dirty(diskUid, coordinates);
        }
    }

    [SubscribeLocalEvent]
    private void OnFtlMapStartup(Entity<FTLMapComponent> ent, ref ComponentStartup args)
        => RemComp<SectorMapLocationComponent>(ent.Owner);

    [SubscribeLocalEvent]
    private void OnFtlComponentShutdown(Entity<FTLComponent> ent, ref ComponentShutdown args)
        => ReleaseEmptySpaceMapLandingReservationForShuttle(ent.Owner);

    [SubscribeLocalEvent]
    private void OnCentralCommandCoordinateDiskStartup(
        Entity<CentralCommandCoordinateDiskComponent> ent,
        ref ComponentStartup args)
    {
        if (GetCentcommMap() is { } mapUid)
            SetCentralCommandDiskDestination(ent.Owner, mapUid);
    }

    [SubscribeLocalEvent]
    private void OnStationPostInit(ref StationPostInitEvent ev)
    {
        if (_stationMap != null && Exists(_stationMap.Value))
            return;

        foreach (var grid in ev.Station.Comp.Grids)
        {
            if (!TryComp(grid, out TransformComponent? xform) ||
                xform.MapUid is not { } mapUid)
                continue;

            var location = EnsureComp<SectorMapLocationComponent>(mapUid);
            location.Coordinates = SectorCoordinate.Zero;
            location.Hidden = false;
            location.IsStation = true;
            location.Station = ev.Station.Owner;
            _stationMap = mapUid;
            return;
        }
    }

    public SectorCoordinate GenerateSectorCoordinate(SectorCoordinate origin, float travelTime)
    {
        if (!origin.IsFinite || !float.IsFinite(travelTime) || travelTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(travelTime), "Sector origin and travel time must be finite and travel time cannot be negative.");

        var direction = _random.NextAngle().ToVec();
        return new SectorCoordinate(origin.X + direction.X * travelTime, origin.Y + direction.Y * travelTime);
    }

    public SectorCoordinate AssignMapAtTravelTime(
        EntityUid mapUid,
        float travelTime,
        SectorCoordinate? origin = null,
        bool hidden = true)
    {
        if (!HasComp<MapComponent>(mapUid))
            throw new ArgumentException($"Entity {ToPrettyString(mapUid)} is not a map.", nameof(mapUid));

        var coordinate = GenerateSectorCoordinate(origin ?? SectorCoordinate.Zero, travelTime);
        SetMapCoordinate(mapUid, coordinate, hidden);
        return coordinate;
    }

    public void SetMapCoordinate(EntityUid mapUid, SectorCoordinate coordinate, bool hidden)
    {
        if (!coordinate.IsFinite)
            throw new ArgumentOutOfRangeException(nameof(coordinate), "Sector coordinates must be finite.");

        var location = EnsureComp<SectorMapLocationComponent>(mapUid);
        location.Coordinates = coordinate;
        location.Hidden = hidden;
    }

    public bool TryGetMapCoordinate(EntityUid mapUid, out SectorCoordinate coordinate)
    {
        if (TryComp<SectorMapLocationComponent>(mapUid, out var location))
        {
            coordinate = location.Coordinates;
            return true;
        }

        coordinate = default;
        return false;
    }

    public SectorCoordinate EnsureMapCoordinate(EntityUid mapUid)
        => TryGetMapCoordinate(mapUid, out var coordinate) ? coordinate : AssignMapAtTravelTime(mapUid, DefaultGeneratedTravelTime);

    public void BindCentralCommandCoordinateDisks(EntityUid mapUid)
    {
        if (!HasComp<MapComponent>(mapUid))
            throw new ArgumentException($"Entity {ToPrettyString(mapUid)} is not a map.", nameof(mapUid));

        var disks = AllEntityQuery<CentralCommandCoordinateDiskComponent, ShuttleDestinationCoordinatesComponent>();
        while (disks.MoveNext(out var diskUid, out _, out _))
        {
            if (TryComp(diskUid, out ShuttleDestinationCoordinatesComponent? coordinates))
                SetCentralCommandDiskDestination(diskUid, mapUid, coordinates);
        }
    }

    private EntityUid? GetCentcommMap()
    {
        var query = AllEntityQuery<StationCentcommComponent>();
        while (query.MoveNext(out _, out var centcomm))
        {
            if (centcomm.MapEntity is { } mapUid && Exists(mapUid))
                return mapUid;
        }

        return null;
    }

    private void SetCentralCommandDiskDestination(
        EntityUid diskUid,
        EntityUid mapUid,
        ShuttleDestinationCoordinatesComponent? coordinates = null)
    {
        if (coordinates == null && !TryComp(diskUid, out coordinates))
            return;

        if (coordinates.Destination == mapUid)
            return;

        coordinates.Destination = mapUid;
        Dirty(diskUid, coordinates);
    }

    public float GetTravelTime(EntityUid shuttleUid, EntityUid targetMapUid, float fallback, float minimum)
    {
        if (Transform(shuttleUid).MapUid is not { } sourceMapUid ||
            sourceMapUid == targetMapUid ||
            !TryGetMapCoordinate(sourceMapUid, out var source) ||
            !TryGetMapCoordinate(targetMapUid, out var target))
            return fallback;

        return MathF.Max(minimum, source.DistanceTo(target));
    }

    public bool IsWithinRange(EntityUid shuttleUid, SectorCoordinate target)
    {
        if (!target.IsFinite ||
            Transform(shuttleUid).MapUid is not { } sourceMapUid ||
            !TryGetMapCoordinate(sourceMapUid, out var source))
            return false;

        var distance = source.DistanceTo(target);
        return distance > 0.01f && distance <= _shuttle.GetFTLRange(shuttleUid);
    }

    public bool IsWithinRange(EntityUid shuttleUid, EntityUid targetMapUid) => TryGetMapCoordinate(targetMapUid, out var target) && IsWithinRange(shuttleUid, target);

    public List<SectorMapDestination> GetVisibleDestinations(EntityUid consoleUid, EntityUid shuttleUid)
    {
        var revealAll = false;
        EntityUid? diskEntityUid = null;
        EntityUid? diskDestination = null;

        if (TryComp<ItemSlotsComponent>(consoleUid, out var slots) &&
            _itemSlots.TryGetSlot(consoleUid, SharedShuttleConsoleComponent.DiskSlotName, out var diskSlot, component: slots) &&
            diskSlot.Item is { Valid: true } disk)
        {
            diskEntityUid = disk;
            revealAll = HasComp<SectorCoordinateRevealComponent>(disk);

            if (TryComp<ShuttleDestinationCoordinatesComponent>(disk, out var coordinates))
                diskDestination = coordinates.Destination;
        }

        var result = new List<SectorMapDestination>();
        var query = AllEntityQuery<SectorMapLocationComponent, FTLDestinationComponent, MapComponent, MetaDataComponent>();

        while (query.MoveNext(out var mapUid, out var location, out _, out var map, out var metadata))
        {
            if (TryComp(mapUid, out SalvageExpeditionComponent? expedition) &&
                !expedition.SectorMapGenerationComplete)
                continue;

            if (!ShouldRevealDestination(location, mapUid, diskDestination, revealAll))
                continue;

            result.Add(new SectorMapDestination(
                GetNetEntity(mapUid),
                location.Coordinates,
                GetDestinationName(location, metadata),
                !IsEmptySpaceMapReservedForOther(mapUid, shuttleUid) &&
                    _shuttle.CanFTLTo(shuttleUid, map.MapId, consoleUid),
                false));
        }

        var destinationQuery = AllEntityQuery<SectorMapLocationComponent, SectorMapDestinationComponent, MetaDataComponent>();
        while (destinationQuery.MoveNext(out var destinationUid, out var location, out var destination, out var metadata))
        {
            if (HasComp<MapComponent>(destinationUid) ||
                destination.GeneratedMap != null ||
                !ShouldRevealDestination(location, destinationUid, diskEntityUid, revealAll))
                continue;

            var authorized = !destination.IsGenerating &&
                (!destination.RequiresCoordinateDisk ||
                    diskEntityUid == destinationUid ||
                    revealAll);
            var name = string.IsNullOrWhiteSpace(destination.Name)
                ? metadata.EntityName
                : destination.Name;
            if (string.IsNullOrWhiteSpace(name))
                name = Loc.GetString("shuttle-console-unknown");

            result.Add(new SectorMapDestination(
                GetNetEntity(destinationUid),
                location.Coordinates,
                name,
                authorized,
                destination.IsGenerating));
        }

        return result;
    }

    public string GetDestinationName(EntityUid mapUid)
    {
        if (TryComp<SectorMapLocationComponent>(mapUid, out var location) && TryComp(mapUid, out MetaDataComponent? metadata))
            return GetDestinationName(location, metadata);

        return Loc.GetString("shuttle-console-unknown");
    }

    public bool CanRevealDestination(EntityUid consoleUid, EntityUid destinationUid)
    {
        if (!TryComp<ItemSlotsComponent>(consoleUid, out var slots) ||
            !_itemSlots.TryGetSlot(consoleUid, SharedShuttleConsoleComponent.DiskSlotName, out var diskSlot, component: slots) ||
            diskSlot.Item is not { Valid: true } disk)
            return false;

        return disk == destinationUid ||
            HasComp<SectorCoordinateRevealComponent>(disk) ||
            TryComp<ShuttleDestinationCoordinatesComponent>(disk, out var coordinates) &&
                coordinates.Destination == destinationUid;
    }

    private string GetDestinationName(
        SectorMapLocationComponent location,
        MetaDataComponent metadata)
    {
        if (location.IsStation)
            return Loc.GetString("sector-map-station");

        return string.IsNullOrWhiteSpace(metadata.EntityName)
            ? Loc.GetString("shuttle-console-unknown")
            : metadata.EntityName;
    }

    public bool ConsumeCoordinateDiskForDestination(EntityUid consoleUid, EntityUid destinationMapUid)
    {
        if (!TryComp<ItemSlotsComponent>(consoleUid, out var slots) ||
            !_itemSlots.TryGetSlot(consoleUid, SharedShuttleConsoleComponent.DiskSlotName, out var diskSlot, component: slots) ||
            diskSlot.Item is not { Valid: true } disk ||
            !TryComp<ShuttleDestinationCoordinatesComponent>(disk, out var coordinates) ||
            coordinates.Destination != destinationMapUid)
            return false;

        QueueDel(disk);
        return true;
    }

    public static bool ShouldRevealDestination(
        SectorMapLocationComponent location,
        EntityUid mapUid,
        EntityUid? diskDestination,
        bool revealAll)
        => !location.Hidden || revealAll || diskDestination == mapUid;

    public EntityUid? GetStationDock(EntityUid mapUid)
    {
        if (TryComp<SectorMapLocationComponent>(mapUid, out var location) &&
            location is { IsStation: true, Station: { } stationUid } &&
            TryComp<StationDataComponent>(stationUid, out var stationData))
            return _station.GetLargestGrid((stationUid, stationData));

        var centcommQuery = EntityQueryEnumerator<StationCentcommComponent>();
        while (centcommQuery.MoveNext(out _, out var centcomm))
            if (centcomm.MapEntity == mapUid && centcomm.Entity is { } grid && Exists(grid))
                return grid;

        return GetLargestGridOnMap(mapUid);
    }

    public bool IsCentcommMap(EntityUid mapUid)
    {
        var query = EntityQueryEnumerator<StationCentcommComponent>();
        while (query.MoveNext(out _, out var centcomm))
        {
            if (centcomm.MapEntity == mapUid)
                return true;
        }

        return false;
    }

    public bool TryGetBeaconCoordinates(EntityUid mapUid, out EntityCoordinates coordinates)
    {
        var query = EntityQueryEnumerator<FTLBeaconComponent, TransformComponent>();

        while (query.MoveNext(out var beaconUid, out _, out var xform))
        {
            if (xform.MapUid != mapUid)
                continue;

            coordinates = new EntityCoordinates(mapUid, _transform.GetWorldPosition(xform));
            return true;
        }

        coordinates = default;
        return false;
    }

    public EntityUid GetOrCreateEmptySpaceMap(SectorCoordinate coordinate)
    {
        if (!coordinate.IsFinite)
            throw new ArgumentOutOfRangeException(nameof(coordinate), "Sector coordinates must be finite.");

        var query = EntityQueryEnumerator<EmptySectorMapComponent, SectorMapLocationComponent>();

        while (query.MoveNext(out var existingMapUid, out _, out var location))
            if (location.Coordinates == coordinate)
                return existingMapUid;

        var mapUid = _map.CreateMap(out _);
        SetMapCoordinate(mapUid, coordinate, hidden: true);
        EnsureComp<EmptySectorMapComponent>(mapUid);
        var destination = EnsureComp<FTLDestinationComponent>(mapUid);
        destination.Enabled = true;
        destination.RequireCoordinateDisk = false;
        destination.BeaconsOnly = false;
        Dirty(mapUid, destination);
        _metaData.SetEntityName(mapUid, Loc.GetString("sector-map-open-space"));
        return mapUid;
    }

    public bool IsEmptySpaceMapReservedForOther(EntityUid mapUid, EntityUid shuttleUid)
        => TryComp(mapUid, out EmptySectorMapComponent? emptyMap) &&
            emptyMap.ReservedForShuttle is { } reserved && reserved != shuttleUid;

    public bool IsEmptySpaceMapReservedByShuttle(EntityUid mapUid, EntityUid shuttleUid)
        => TryComp(mapUid, out EmptySectorMapComponent? emptyMap) &&
            emptyMap.ReservedForShuttle == shuttleUid;

    public bool TryReserveEmptySpaceMapLanding(EntityUid mapUid, EntityUid shuttleUid)
    {
        if (!TryComp(mapUid, out EmptySectorMapComponent? emptyMap) ||
            IsEmptySpaceMapReservedForOther(mapUid, shuttleUid))
            return false;

        emptyMap.ReservedForShuttle = shuttleUid;
        return true;
    }

    public void ReleaseEmptySpaceMapLanding(EntityUid mapUid, EntityUid shuttleUid)
    {
        if (TryComp(mapUid, out EmptySectorMapComponent? emptyMap) &&
            emptyMap.ReservedForShuttle == shuttleUid)
        {
            emptyMap.ReservedForShuttle = null;
        }
    }

    private void ReleaseEmptySpaceMapLandingReservationForShuttle(EntityUid shuttleUid)
    {
        var query = AllEntityQuery<EmptySectorMapComponent>();
        while (query.MoveNext(out var mapUid, out var emptyMap))
            if (emptyMap.ReservedForShuttle == shuttleUid)
                emptyMap.ReservedForShuttle = null;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _nextEmptyMapCleanup -= TimeSpan.FromSeconds(frameTime);
        if (_nextEmptyMapCleanup > TimeSpan.Zero)
            return;

        _nextEmptyMapCleanup = _emptyMapCleanupInterval;
        CleanupEmptyMaps();
    }

    private EntityUid? GetLargestGridOnMap(EntityUid mapUid)
    {
        if (!TryComp<MapComponent>(mapUid, out var map))
            return null;

        EntityUid? largest = null;
        var largestArea = 0f;
        foreach (var grid in _map.GetAllGrids(map.MapId))
        {
            if (grid.Owner == mapUid)
                continue;

            var area = grid.Comp.LocalAABB.Width * grid.Comp.LocalAABB.Height;
            if (area <= largestArea)
                continue;

            largest = grid.Owner;
            largestArea = area;
        }

        return largest;
    }

    private void CleanupEmptyMaps()
    {
        var occupied = new HashSet<EntityUid>();
        var shuttleQuery = EntityQueryEnumerator<ShuttleComponent, TransformComponent>();

        while (shuttleQuery.MoveNext(out _, out _, out var xform))
            if (xform.MapUid is { } mapUid)
                occupied.Add(mapUid);

        foreach (var session in _players.Sessions)
        {
            if (session.AttachedEntity is not { } attached ||
                !TryComp(attached, out TransformComponent? xform) ||
                xform.MapUid is not { } sessionMapUid)
                continue;

            occupied.Add(sessionMapUid);
        }

        var ftlQuery = EntityQueryEnumerator<FTLComponent>();
        while (ftlQuery.MoveNext(out _, out var ftl))
        {
            if (ftl.SourceMapUid is { } sourceMap)
                occupied.Add(sourceMap);

            if (_transform.GetMap(ftl.TargetCoordinates) is { } targetMap)
                occupied.Add(targetMap);
        }

        var transformQuery = EntityQueryEnumerator<TransformComponent>();
        while (transformQuery.MoveNext(out var entity, out var xform))
            if (xform.MapUid is { } mapUid && entity != mapUid)
                occupied.Add(mapUid);

        var emptyQuery = EntityQueryEnumerator<EmptySectorMapComponent, MapComponent>();
        while (emptyQuery.MoveNext(out var mapUid, out _, out _))
            if (!occupied.Contains(mapUid))
                QueueDel(mapUid);
    }
}
