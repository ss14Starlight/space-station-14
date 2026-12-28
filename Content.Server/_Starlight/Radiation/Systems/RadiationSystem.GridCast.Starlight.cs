using System.Buffers;
using System.Collections.Concurrent;
using Content.Shared.Radiation.Systems;
using Content.Shared.Xenoarchaeology.Artifact.Components;
using JetBrains.Annotations;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Threading;

// ReSharper disable once CheckNamespace
namespace Content.Server.Radiation.Systems;

public sealed partial class RadiationSystem
{
    [UsedImplicitly]
    private readonly record struct RadiationJob : IParallelRobustJob
    {
        public int BatchSize => 5;
        public required RadiationSystem System { get; init; }
        public required B2DynamicTree<EntityUid> SourceTree { get; init; }
        public required Dictionary<EntityUid, SourceData> SourceDataMap { get; init; }
        public required List<EntityUid> Destinations { get; init; }
        public required float[] Results { get; init; }
        public required ConcurrentBag<DebugRadiationRay>? DebugRays { get; init; }
        public required bool Debug { get; init; }

        public void Execute(int index)
        {
            var destUid = Destinations[index];
            if (System.Deleted(destUid) || !System.TryComp(destUid, out TransformComponent? destTrs))
            {
                Results[index] = 0;
                return;
            }

            var nearbySourcesArray = ArrayPool<EntityUid>.Shared.Rent(256);

            var gridList = new List<Entity<MapGridComponent>>(8);

            try
            {
                var destWorld = System._transform.GetWorldPosition(destTrs);
                var rads = 0f;
                var destMapId = destTrs.MapID;

                var queryAabb = new Box2(destWorld, destWorld);

                var state = (nearbySourcesArray, 0, SourceTree);
                SourceTree.Query(ref state,
                    static (ref (EntityUid[] arr, int count, B2DynamicTree<EntityUid> tree) tuple,
                        DynamicTree.Proxy proxy) =>
                    {
                        if (tuple.count >= tuple.arr.Length)
                            return true;

                        var uid = tuple.tree.GetUserData(proxy);
                        tuple.arr[tuple.count++] = uid;
                        return true;
                    },
                    in queryAabb);

                var nearbySourcesSpan = nearbySourcesArray.AsSpan(0, state.Item2);

                foreach (var sourceUid in nearbySourcesSpan)
                {
                    //Starlight Edit: Don't apply an artifact's radiation to itself
                    if (sourceUid == destUid && System.HasComp<XenoArtifactComponent>(destUid))
                        continue;
                    if (!SourceDataMap.TryGetValue(sourceUid, out var source)
                        || source.Transform.MapID != destMapId)
                        continue;
                    var delta = source.WorldPosition - destWorld;
                    if (delta.LengthSquared() > source.MaxRange * source.MaxRange)
                        continue;
                    var dist = delta.Length();
                    var radsAfterDist = source.Intensity - source.Slope * dist;
                    if (radsAfterDist < System.MinIntensity)
                        continue;
                    if (System.Irradiate(source, destUid, destTrs, destWorld, Debug, gridList) is not { } ray)
                        continue;

                    if (ray.ReachedDestination)
                        rads += ray.Rads;

                    DebugRays?.Add(new DebugRadiationRay(
                        ray.MapId,
                        System.GetNetEntity(ray.SourceUid),
                        ray.Source,
                        System.GetNetEntity(ray.DestinationUid),
                        ray.Destination,
                        ray.Rads,
                        ray.Blockers ?? new Dictionary<NetEntity, List<(Vector2i, float)>>())
                    );
                }

                rads = System.GetAdjustedRadiationIntensity(destUid, rads);
                Results[index] = rads;
            }
            finally
            {
                ArrayPool<EntityUid>.Shared.Return(nearbySourcesArray);
            }
        }
    }
}
