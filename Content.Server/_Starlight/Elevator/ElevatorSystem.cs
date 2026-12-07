using System.Linq;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Parallax;
using Content.Server.Procedural;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared.Damage.Systems;
using Content.Shared.DeviceLinking;
using Content.Shared.DeviceLinking.Events;
using Robust.Shared.CPUJob.JobQueues;
using Robust.Shared.CPUJob.JobQueues.Queues;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.Elevator;

public sealed partial class ElevatorSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly AtmosphereSystem _atmos = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly BiomeSystem _biome = default!;
    [Dependency] private readonly DockingSystem _docking = default!;
    [Dependency] private readonly DungeonSystem _dungeon = default!;
    [Dependency] private readonly MapLoaderSystem _loader = default!;
    [Dependency] private readonly MetaDataSystem _metaData = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly ShuttleSystem _shuttle = default!;

    private const double ShaftJobTime = 0.002;

    private readonly JobQueue _queue = new();

    public override void Initialize()
    {
        // Yeah, I know about the codegen subscription attribute, and I do not like it
        SubscribeLocalEvent<ElevatorComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ElevatorComponent, MoveEvent>(OnMoved);
        SubscribeLocalEvent<ElevatorComponent, SignalReceivedEvent>(OnSignal);
        SubscribeLocalEvent<ElevatorCabinComponent, SignalReceivedEvent>(OnCabinSignal);
    }

    public override void Update(float frameTime)
    {
        _queue.Process();
        UpdateTravel();
    }

    private void OnMapInit(Entity<ElevatorComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.Seed == 0)
            ent.Comp.Seed = _random.Next();

        _transform.SetLocalRotation(ent.Owner, Transform(ent).LocalRotation + Angle.FromDegrees(180));

        TrySpawnCabin(ent);

        _queue.EnqueueJob(new ElevatorShaftJob(
            ShaftJobTime,
            EntityManager,
            _proto,
            _atmos,
            _biome,
            _dungeon,
            _loader,
            _map,
            _metaData,
            ent,
            ent.Comp.Seed));
    }

    private void OnMoved(Entity<ElevatorComponent> ent, ref MoveEvent args)
    {
        if (args.OldRotation.EqualsApprox(args.NewRotation) || ent.Comp.ArrivesAt != null || ent.Comp.AtBottom)
            return;

        if (ent.Comp.CabinGrid is not { } cabin || TerminatingOrDeleted(cabin))
            return;

        if (TryComp<DockingComponent>(ent, out var dock) && dock.Docked)
            _docking.Undock((ent.Owner, dock));

        if (!TryDock(cabin, ent.Owner))
            Log.Error($"Could not re-dock the cabin to {ToPrettyString(ent)} after it was turned.");
    }

    private void TrySpawnCabin(Entity<ElevatorComponent> ent)
    {
        _map.CreateMap(out var mapId);

        if (_loader.TryLoadGrid(mapId, ent.Comp.Cabin, out var cabin) && TryDock(cabin.Value.Owner, ent.Owner))
        {
            ent.Comp.CabinGrid = cabin.Value.Owner;

            if (GetDock(cabin.Value.Owner) is { } cabinDoor && TryComp<ElevatorCabinComponent>(cabinDoor.Owner, out var inside))
            {
                inside.Elevator = ent.Owner;
                ReportCabinLinks(cabin.Value.Owner, cabinDoor.Owner);
            }
        }
        else
            Log.Error($"Could not dock the cabin {ent.Comp.Cabin} to {ToPrettyString(ent)}.");

        _map.DeleteMap(mapId);
    }

    private bool TryDock(EntityUid cabin, EntityUid door)
    {
        if (!TryComp<DockingComponent>(door, out var dock))
        {
            Log.Error($"{ToPrettyString(door)} has no docking port to hold the cabin.");
            return false;
        }

        if (Transform(door).GridUid is not { } targetGrid || GetDock(cabin) is not { } cabinDock)
            return false;

        var config = _docking.GetDockingConfig(cabin, targetGrid, cabinDock.Owner, cabinDock.Comp, door, dock);

        if (config == null)
        {
            Log.Error($"No docking config: cabin {ToPrettyString(cabin)} bounds {Comp<MapGridComponent>(cabin).LocalAABB} on map {ToPrettyString(Transform(cabin).MapUid)}, "
                + $"berth {ToPrettyString(door)} rot {Transform(door).LocalRotation} docked {dock.Docked} on grid {ToPrettyString(targetGrid)}, "
                + $"cabin dock {ToPrettyString(cabinDock.Owner)} anchored {Transform(cabinDock.Owner).Anchored} docked {cabinDock.Comp.Docked}.");
            return false;
        }

        _shuttle.FTLDock((cabin, Transform(cabin)), config);
        return true;
    }

    private void ReportCabinLinks(EntityUid cabin, EntityUid door)
    {
        var sinkPorts = TryComp<DeviceLinkSinkComponent>(door, out var sink) ? string.Join(",", sink.Ports) : "no sink";
        Log.Info($"Cabin {ToPrettyString(cabin)}: door {ToPrettyString(door)} sink ports [{sinkPorts}].");

        var children = Transform(cabin).ChildEnumerator;

        while (children.MoveNext(out var child))
        {
            if (!TryComp<DeviceLinkSourceComponent>(child, out var source))
                continue;

            var links = string.Join("; ", source.LinkedPorts.Select(p => $"{ToPrettyString(p.Key)}=>{string.Join(",", p.Value)}"));
            Log.Info($"Cabin source {ToPrettyString(child)} ports [{string.Join(",", source.Ports)}] links [{links}].");
        }
    }

    private Entity<DockingComponent>? GetDock(EntityUid grid)
    {
        var docks = _docking.GetDocks(grid);
        return docks.Count > 0 ? docks[0] : null;
    }
}
