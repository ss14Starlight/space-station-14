using System.Linq;
using Content.Server.Worldgen.Components;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

// ReSharper disable CheckNamespace
namespace Content.Server.Worldgen.Systems;

public sealed partial class ChunkOwnedEntitySystem : BaseWorldSystem
{
    private readonly Dictionary<EntityUid, EntityUid> _entityToChunk = new();
    private readonly Dictionary<EntityUid, HashSet<EntityUid>> _chunkToEntities = new();
    private readonly HashSet<EntityUid> _updateQueue = new();

    private float _updateTimer;
    private const float UpdateInterval = 1f;

    [SubscribeLocalEvent]
    private void OnOwnedEntityStartup(Entity<ChunkOwnedEntityComponent> ent, ref ComponentStartup args)
        => _updateQueue.Add(ent.Owner);

    [SubscribeLocalEvent]
    private void OnOwnedEntityShutdown(Entity<ChunkOwnedEntityComponent> ent, ref ComponentShutdown args)
        => _updateQueue.Add(ent.Owner);

    [SubscribeLocalEvent]
    private void OnOwnedEntityMoved(Entity<ChunkOwnedEntityComponent> ent, ref MoveEvent args)
        => _updateQueue.Add(ent.Owner);

    [SubscribeLocalEvent]
    private void OnChunkUnloaded(Entity<WorldChunkComponent> ent, ref WorldChunkUnloadedEvent args)
    {
        if (!_chunkToEntities.TryGetValue(ent.Owner, out var ownedEntities))
            return;

        foreach (var uid in ownedEntities.ToArray())
        {
            if (TryComp(uid, out TransformComponent? xform)
                && xform.MapUid == ent.Comp.Map
                && GetChunkCoords(uid, xform) == ent.Comp.Coordinates)
            {
                QueueDel(uid);
                continue;
            }

            UpdateOwnedEntity(uid);
        }
    }

    /// <summary>
    /// Reassigns queued entities to loaded chunks and deletes those without a loaded worldgen chunk.
    /// </summary>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _updateTimer += frameTime;
        if (_updateTimer < UpdateInterval)
            return;

        _updateTimer -= UpdateInterval;
        if (_updateQueue.Count == 0)
            return;

        var pending = _updateQueue.ToArray();
        _updateQueue.Clear();

        foreach (var entity in pending)
            UpdateOwnedEntity(entity);
    }

    /// <summary>
    /// Spawns and tracks an entity. Ownership updates run every second; entities outside a worldgen map
    /// or loaded chunk are deleted.
    /// </summary>
    public EntityUid GenerateEntity(EntProtoId spawnProto, EntityCoordinates coordinates)
    {
        var spawned = SpawnAtPosition(spawnProto, coordinates);
        EnsureComp<ChunkOwnedEntityComponent>(spawned);
        return spawned;
    }

    /// <summary>
    /// Tracks an existing entity. Ownership updates run every second; entities outside a worldgen map
    /// or loaded chunk are deleted.
    /// </summary>
    public void BeginTrackingEntity(Entity<TransformComponent?> entity)
    {
        if (!Resolve(entity.Owner, ref entity.Comp))
            return;

        EnsureComp<ChunkOwnedEntityComponent>(entity.Owner);
    }

    private void UpdateOwnedEntity(EntityUid uid)
    {
        if (TerminatingOrDeleted(uid))
        {
            RemoveFromCache(uid);
            return;
        }

        if (!HasComp<ChunkOwnedEntityComponent>(uid))
        {
            RemoveFromCache(uid);
            return;
        }

        if (!TryComp(uid, out TransformComponent? xform)
            || xform.MapUid is not { } map
            || !TryComp<WorldControllerComponent>(map, out var controller))
        {
            QueueDel(uid);
            return;
        }

        var chunk = GetOrCreateChunk(GetChunkCoords(uid, xform), map, controller);
        if (chunk is not { } chunkUid
            || !TryComp<WorldChunkComponent>(chunkUid, out _)
            || !HasComp<LoadedChunkComponent>(chunkUid))
        {
            QueueDel(uid);
            return;
        }

        if (_entityToChunk.TryGetValue(uid, out var previousChunk))
        {
            if (previousChunk == chunkUid)
            {
                Comp<ChunkOwnedEntityComponent>(uid).OwningChunk = chunkUid;
                return;
            }

            RemoveFromChunk(uid, previousChunk);
        }

        if (!_chunkToEntities.TryGetValue(chunkUid, out var entities))
        {
            entities = new HashSet<EntityUid>();
            _chunkToEntities.Add(chunkUid, entities);
        }

        entities.Add(uid);
        _entityToChunk[uid] = chunkUid;
        Comp<ChunkOwnedEntityComponent>(uid).OwningChunk = chunkUid;
    }

    private void RemoveFromCache(EntityUid uid)
    {
        if (_entityToChunk.TryGetValue(uid, out var chunk))
            RemoveFromChunk(uid, chunk);
    }

    private void RemoveFromChunk(EntityUid uid, EntityUid chunk)
    {
        _entityToChunk.Remove(uid);

        if (!_chunkToEntities.TryGetValue(chunk, out var entities))
            return;

        entities.Remove(uid);
        if (entities.Count == 0)
            _chunkToEntities.Remove(chunk);
    }
}
