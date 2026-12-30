using System.Linq;
using Content.Server.MiningFluid.Components;
using Content.Server.Worldgen.Components.Debris;
using Content.Shared.Atmos;
using Robust.Server.GameObjects;
using Robust.Shared.Map.Components;
using Robust.Shared.Random;

// ReSharper disable CheckNamespace
namespace Content.Server.MiningFluid;

public sealed partial class TrappedFluidSystem : EntitySystem
{
    [Dependency] private MapSystem _mapSystem = default!;
    [Dependency] private IRobustRandom _random = default!;

    private EntityQuery<MapGridComponent> _gridQuery;
    private EntityQuery<BlobFloorPlanBuilderComponent> _floorPlanBuilderQuery;
    private readonly Queue<Entity<TrappedFluidComponent>> _pendingSeed = new();

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        _gridQuery = GetEntityQuery<MapGridComponent>();
        _floorPlanBuilderQuery = GetEntityQuery<BlobFloorPlanBuilderComponent>();
    }

    [SubscribeLocalEvent]
    private void OnTrappedFluidStartup(Entity<TrappedFluidComponent> ent, ref ComponentStartup args)
    {
        if (!ent.Comp.Seeded)
            _pendingSeed.Enqueue(ent);
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_pendingSeed.Count == 0)
            return;

        var toRequeue = new HashSet<Entity<TrappedFluidComponent>>();
        while (_pendingSeed.TryDequeue(out var entity))
        {
            if (TrySeed(entity) == TrySeedStatus.Retry)
                toRequeue.Add(entity);
        }

        foreach (var entity in toRequeue)
            _pendingSeed.Enqueue(entity);
    }

    private TrySeedStatus TrySeed(Entity<TrappedFluidComponent> ent)
    {
        if (ent.Comp.Seeded)
            return TrySeedStatus.Complete;

        if (!_gridQuery.TryComp(ent, out var mapGrid) || mapGrid == null)
            return TrySeedStatus.DoNotTry;

        if (_floorPlanBuilderQuery.HasComp(ent))
            return TrySeedStatus.Retry;

        var totalTiles = _mapSystem.GetAllTiles(ent, mapGrid).Count();
        var lowerBound = Math.Clamp(ent.Comp.SeedLowerBound, 0f, 1f);
        var upperBound = Math.Clamp(ent.Comp.SeedUpperBound, 0f, 1f);
        var multiplier = _random.NextFloat(lowerBound, upperBound);

        var seedMixture = new GasMixture(ent.Comp.StaticMixture);
        foreach (var (gas, fluid) in ent.Comp.VariableMixture)
        {
            if (fluid.Moles <= 0 || fluid.Probability <= 0 || !_random.Prob(fluid.Probability))
                continue;

            seedMixture.AdjustMoles(gas, fluid.Moles);
        }

        ent.Comp.Air = new GasMixture(seedMixture)
        {
            Volume = totalTiles * Atmospherics.CellVolume,
        };
        ent.Comp.Air.Multiply(multiplier * totalTiles);
        ent.Comp.Seeded = true;
        return TrySeedStatus.Complete;
    }

    private enum TrySeedStatus
    {
        DoNotTry,
        Retry,
        Complete,
    }
}
