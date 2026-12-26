using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Parallax;
using Content.Server.Procedural;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Gravity;
using Content.Shared.Parallax.Biomes;
using Robust.Shared.CPUJob.JobQueues;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Elevator;

public sealed class ElevatorShaftJob : Job<EntityUid?>
{
    private readonly IEntityManager _entManager;
    private readonly IPrototypeManager _proto;
    private readonly AtmosphereSystem _atmos;
    private readonly BiomeSystem _biome;
    private readonly DungeonSystem _dungeon;
    private readonly MapLoaderSystem _loader;
    private readonly SharedMapSystem _map;
    private readonly MetaDataSystem _metaData;

    private readonly Entity<ElevatorComponent> _elevator;
    private readonly int _seed;

    public ElevatorShaftJob(
        double maxTime,
        IEntityManager entManager,
        IPrototypeManager proto,
        AtmosphereSystem atmos,
        BiomeSystem biome,
        DungeonSystem dungeon,
        MapLoaderSystem loader,
        SharedMapSystem map,
        MetaDataSystem metaData,
        Entity<ElevatorComponent> elevator,
        int seed,
        CancellationToken cancellation = default) : base(maxTime, cancellation)
    {
        _entManager = entManager;
        _proto = proto;
        _atmos = atmos;
        _biome = biome;
        _dungeon = dungeon;
        _loader = loader;
        _map = map;
        _metaData = metaData;
        _elevator = elevator;
        _seed = seed;
    }

    protected override async Task<EntityUid?> Process()
    {
        var mapUid = _map.CreateMap(out var mapId, runMapInit: false);
        var grid = _entManager.EnsureComponent<MapGridComponent>(mapUid);
        _metaData.SetEntityName(mapUid, "Underground");

        var biome = _entManager.AddComponent<BiomeComponent>(mapUid);
        _biome.SetTemplate(mapUid, biome, _proto.Index(_elevator.Comp.Biome));
        _biome.SetSeed(mapUid, biome, _seed);
        _entManager.Dirty(mapUid, biome);

        var gravity = _entManager.EnsureComponent<GravityComponent>(mapUid);
        gravity.Enabled = true;
        _entManager.Dirty(mapUid, gravity);

        var moles = new float[Atmospherics.AdjustedNumberOfGases];
        moles[(int)Gas.Oxygen] = Atmospherics.OxygenMolesStandard;
        moles[(int)Gas.Nitrogen] = Atmospherics.NitrogenMolesStandard;
        var atmosphere = _entManager.EnsureComponent<MapAtmosphereComponent>(mapUid);
        _atmos.SetMapSpace(mapUid, false, atmosphere);
        _atmos.SetMapGasMixture(mapUid, new GasMixture(moles, _elevator.Comp.Temperature), atmosphere);

        var light = _entManager.EnsureComponent<MapLightComponent>(mapUid);
        light.AmbientLightColor = _elevator.Comp.AmbientLight;
        _entManager.Dirty(mapUid, light);

        _map.InitializeMap(mapId);

        var pad = Box2.CenteredAround(_elevator.Comp.OutpostOffset, new Vector2(_elevator.Comp.OutpostPad));
        _biome.ReserveTiles(mapUid, pad, []);

        var reach = 0f;

        if (_loader.TryLoadGrid(mapId, _elevator.Comp.Outpost, out var outpost, offset: _elevator.Comp.OutpostOffset))
        {
            _elevator.Comp.OutpostGrid = outpost.Value.Owner;
            AdoptBerths(outpost.Value.Owner);

            var bounds = _entManager.GetComponent<MapGridComponent>(outpost.Value.Owner).LocalAABB
                .Translated(_elevator.Comp.OutpostOffset)
                .Enlarged(_elevator.Comp.Clearance);

            _biome.ReserveTiles(mapUid, bounds, []);
            StripBiome(mapUid, grid, bounds);
            reach = MathF.Max(bounds.TopRight.Length(), bounds.BottomLeft.Length());
        }

        var rotation = _dungeon.GetDungeonRotation(_seed);
        var distance = reach + _elevator.Comp.FirstDungeonOffset;

        foreach (var configId in _elevator.Comp.Dungeons)
        {
            var offset = rotation.RotateVec(new Vector2(0f, distance));

            try
            {
                await WaitAsyncTask(_dungeon.GenerateDungeonAsync(_proto.Index(configId), mapUid, grid, (Vector2i)offset, _seed));
            }
            catch
            {
                _entManager.DeleteEntity(mapUid);
                throw;
            }

            distance += _elevator.Comp.DungeonSpacing;
            rotation += Angle.FromDegrees(137);
        }

        if (_entManager.Deleted(_elevator.Owner))
        {
            _entManager.DeleteEntity(mapUid);
            return null;
        }

        _elevator.Comp.Shaft = mapUid;
        return mapUid;
    }

    private void AdoptBerths(EntityUid outpost)
    {
        var children = _entManager.GetComponent<TransformComponent>(outpost).ChildEnumerator;

        while (children.MoveNext(out var child))
        {
            if (_entManager.TryGetComponent<ElevatorBerthComponent>(child, out var berth))
                berth.Elevator = _elevator.Owner;
        }
    }

    private void StripBiome(EntityUid mapUid, MapGridComponent grid, Box2 bounds)
    {
        var tiles = _map.GetLocalTilesIntersecting(mapUid, grid, bounds, false);
        var doomed = new List<EntityUid>();

        foreach (var tile in tiles)
        {
            _map.GetAnchoredEntities((mapUid, grid), tile.GridIndices, doomed);
        }

        foreach (var ent in doomed)
        {
            _entManager.QueueDeleteEntity(ent);
        }
    }
}
