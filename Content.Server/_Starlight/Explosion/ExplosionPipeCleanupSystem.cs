using System.Linq;
using Content.Server.Atmos.Piping.Components;
using Content.Server.Construction.Components;
using Content.Server.Destructible;
using Content.Server.Destructible.Thresholds.Behaviors;
using Content.Shared.Destructible;
using Content.Shared.Disposal.Tube;
using Content.Shared.Explosion;
using Content.Shared.Tag;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Explosion;

public sealed partial class ExplosionPipeCleanupSystem : EntitySystem
{
    private static readonly ProtoId<TagPrototype> _plumbingDuctTag = "PlumbingDuct";
    private const string NuclearRoundEndExplosionId = "NuclearRoundEnd";

    [Dependency] private DestructibleSystem _destructible = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private TagSystem _tags = default!;

    [SubscribeLocalEvent(before: [typeof(SharedTransformSystem)])]
    private void OnTileChanged(ref TileChangedEvent args)
    {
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

        var gasPipes = EntityQueryEnumerator<AtmosUnsafeUnanchorComponent, TransformComponent>();
        while (gasPipes.MoveNext(out var uid, out _, out var xform))
        {
            if (IsOnRemovedTile(xform, gridUid, grid, emptyTiles))
                pipesToBreak.Add(uid);
        }

        var disposalPipes = EntityQueryEnumerator<DisposalTubeComponent, TransformComponent>();
        while (disposalPipes.MoveNext(out var uid, out _, out var xform))
        {
            if (IsOnRemovedTile(xform, gridUid, grid, emptyTiles))
                pipesToBreak.Add(uid);
        }

        var plumbingDucts = EntityQueryEnumerator<TagComponent, TransformComponent>();
        while (plumbingDucts.MoveNext(out var uid, out _, out var xform))
        {
            if (_tags.HasTag(uid, _plumbingDuctTag) && IsOnRemovedTile(xform, gridUid, grid, emptyTiles))
                pipesToBreak.Add(uid);
        }

        foreach (var uid in pipesToBreak.ToArray())
            BreakOrDelete(uid);
    }

    [SubscribeLocalEvent]
    private void OnGetExplosionResistance(Entity<TagComponent> ent, ref GetExplosionResistanceEvent args)
    {
        if (string.Equals(args.ExplosionPrototype, NuclearRoundEndExplosionId, StringComparison.Ordinal)
            && _tags.HasTag(ent.Owner, _plumbingDuctTag))
        {
            args.DamageCoefficient = 0;
        }
    }

    [SubscribeLocalEvent]
    private void OnPlumbingDuctBreakage(Entity<TagComponent> ent, ref BreakageEventArgs args)
    {
        if (_tags.HasTag(ent.Owner, _plumbingDuctTag) && Transform(ent.Owner).Anchored)
            _transform.Unanchor(ent.Owner);
    }

    private void BreakOrDelete(EntityUid uid)
    {
        if (EntityManager.IsQueuedForDeletion(uid))
            return;

        if (TryComp<ConstructionComponent>(uid, out var construction)
            && string.Equals(construction.Node, "broken", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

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
                {
                    broken.IsBroken = true;
                }

                return;
            }
        }

        QueueDel(uid);
    }

    private bool IsOnRemovedTile(TransformComponent xform, EntityUid gridUid,MapGridComponent grid,HashSet<Vector2i> emptyTiles) =>
        xform.ParentUid == gridUid && emptyTiles.Contains(_map.CoordinatesToTile(gridUid, grid, xform.Coordinates));
}
