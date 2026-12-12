using System.Linq;
using Content.Server.Atmos.Piping.Components;
using Content.Server.Construction.Components;
using Content.Server.Destructible;
using Content.Server.Destructible.Thresholds.Behaviors;
using Content.Server.Explosion.EntitySystems;
using Content.Shared.Destructible;
using Content.Shared.Disposal.Tube;
using Content.Shared.Tag;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Explosion;

public sealed partial class ExplosionPipeCleanupSystem : EntitySystem
{
    private static readonly ProtoId<TagPrototype> _plumbingDuctTag = "PlumbingDuct";

    [Dependency] private DestructibleSystem _destructible = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private TagSystem _tags = default!;

    [SubscribeLocalEvent(before: [typeof(SharedTransformSystem)])]
    private void OnTileChanged(ref TileChangedEvent args)
    {
        if (!_explosion.IsApplyingExplosionTileChanges)
            return;

        var emptyTiles = new HashSet<Vector2i>();
        foreach (var change in args.Changes)
        {
            if (change.NewTile.IsEmpty)
                emptyTiles.Add(change.GridIndices);
        }

        if (emptyTiles.Count == 0)
            return;

        var gridUid = args.Entity.Owner;
        var grid = args.Entity.Comp;
        var pipesToBreak = new HashSet<EntityUid>();
        var candidates = _lookup.GetLocalEntitiesIntersecting(gridUid, emptyTiles, LookupFlags.Uncontained);
        foreach (var uid in candidates)
        {
            if (!TryComp(uid, out TransformComponent? xform) || !IsOnRemovedTile(xform, gridUid, grid, emptyTiles))
                continue;

            if (HasComp<AtmosUnsafeUnanchorComponent>(uid)
                || HasComp<DisposalTubeComponent>(uid)
                || _tags.HasTag(uid, _plumbingDuctTag))
                pipesToBreak.Add(uid);
        }

        foreach (var uid in pipesToBreak.ToArray())
            BreakOrDelete(uid);
    }

    private void BreakOrDelete(EntityUid uid)
    {
        if (EntityManager.IsQueuedForDeletion(uid))
            return;

        if (TryComp<ConstructionComponent>(uid, out var construction)
            && string.Equals(construction.Node, "broken", StringComparison.OrdinalIgnoreCase))
            return;

        if (TryComp<DestructibleComponent>(uid, out var destructible))
        {
            if (destructible.IsBroken)
                return;

            var threshold = destructible.Thresholds.FirstOrDefault(threshold =>
                threshold.Behaviors.OfType<DoActsBehavior>()
                    .Any(behavior => behavior.HasAct(ThresholdActs.Breakage)));

            if (threshold != null)
            {
                _destructible.Execute(threshold, uid);
                if (Exists(uid)
                    && !EntityManager.IsQueuedForDeletion(uid)
                    && TryComp(uid, out DestructibleComponent? broken))
                    broken.IsBroken = true;

                return;
            }
        }

        QueueDel(uid);
    }

    private bool IsOnRemovedTile(TransformComponent xform, EntityUid gridUid,MapGridComponent grid,HashSet<Vector2i> emptyTiles) =>
        xform.ParentUid == gridUid && emptyTiles.Contains(_map.CoordinatesToTile(gridUid, grid, xform.Coordinates));
}
