using Content.Shared.Body.Components;
using Content.Shared.Body.Organ;
using Content.Shared.Body.Part;
using Content.Shared.Implants.Components;
using Content.Shared.Damage;
using Content.Shared.Tag;
using Content.Server.Destructible;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

// ReSharper disable CheckNamespace
namespace Content.Server.Explosion.EntitySystems;

public sealed partial class ExplosionSystem
{
    internal int LastProcessedTiles { get; private set; }
    internal double LastUpdateMilliseconds { get; private set; }
    internal bool ReuseEntityListBuffer { get; set; } = true;

    private const string NuclearRoundEndExplosionId = "NuclearRoundEnd";
    private static readonly ProtoId<TagPrototype> PlumbingDuctTag = "PlumbingDuct";

    [Dependency] private TagSystem _tags = default!;

    public bool IsApplyingExplosionTileChanges { get; internal set; }

    internal readonly record struct DeferredPipeDamageInfo(
        DamageSpecifier Damage,
        float ThrowForce,
        TransformComponent Xform);

    internal bool ShouldDeferPlumbingDuctDamage(EntityUid uid, string explosionPrototype)
        => string.Equals(explosionPrototype, NuclearRoundEndExplosionId, StringComparison.Ordinal)
            && _tags.HasTag(uid, PlumbingDuctTag)
            && (!TryComp<DestructibleComponent>(uid, out var destructible) || !destructible.IsBroken);

    internal void ProcessDeferredPipeDamage(
        EntityUid uid,
        MapCoordinates epicenter,
        DamageSpecifier? damage,
        float throwForce,
        string id,
        TransformComponent xform,
        float? fireStacks,
        EntityUid? cause,
        HashSet<EntityUid> internalBodies)
        => ProcessEntity(uid, epicenter, damage, throwForce, id, xform, fireStacks, cause, internalBodies);

    private static readonly TimeSpan _nodeGroupPauseWarningInterval = TimeSpan.FromMinutes(1);

    private TimeSpan? _nodeGroupPauseStartedAt;
    private TimeSpan _nextNodeGroupPauseWarningAt;

    private void UpdateNodeGroupPauseWatchdog()
    {
        if (!_nodeGroupSystem.PauseUpdating && !_pathfindingSystem.PauseUpdating)
        {
            _nodeGroupPauseStartedAt = null;
            _nextNodeGroupPauseWarningAt = TimeSpan.Zero;
            return;
        }

        if (_activeExplosion == null && _explosionQueue.Count == 0)
        {
            Log.Error($"Explosion updates were left paused with no active or queued explosion " +
                $"(node groups: {_nodeGroupSystem.PauseUpdating}, pathfinding: {_pathfindingSystem.PauseUpdating}); resuming updates.");
            _nodeGroupSystem.PauseUpdating = false;
            _pathfindingSystem.PauseUpdating = false;
            _nodeGroupPauseStartedAt = null;
            _nextNodeGroupPauseWarningAt = TimeSpan.Zero;
            return;
        }

        var now = _timing.RealTime;
        if (_nodeGroupPauseStartedAt is not { } pauseStartedAt)
        {
            _nodeGroupPauseStartedAt = now;
            _nextNodeGroupPauseWarningAt = now + _nodeGroupPauseWarningInterval;
            return;
        }

        if (now < _nextNodeGroupPauseWarningAt)
            return;

        var pausedFor = now - pauseStartedAt;
        Log.Warning($"Explosion processing has kept node group/pathfinding updates paused for {pausedFor:c} " +
            $"(active explosion: {_activeExplosion != null}, queued explosions: {_explosionQueue.Count}, " +
            $"node groups: {_nodeGroupSystem.PauseUpdating}, pathfinding: {_pathfindingSystem.PauseUpdating}).");
        _nextNodeGroupPauseWarningAt = now + _nodeGroupPauseWarningInterval;
    }

    private void AddExplosionCause(QueuedExplosion explosion, EntityUid? cause, EntityUid? internalBody)
    {
        if (cause is not { } causeUid)
            return;

        if (!explosion.Causes.Contains(causeUid))
            explosion.Causes.Add(causeUid);

        if (internalBody is { } body)
            explosion.InternalBodies.Add(body);
    }

    private static bool HasSameInternalBodies(HashSet<EntityUid> internalBodies, EntityUid? internalBody)
        => internalBody is { } body
            ? internalBodies.Count == 1 && internalBodies.Contains(body)
            : internalBodies.Count == 0;

    private EntityUid? FindContainingBody(EntityUid cause)
    {
        while (TryComp(cause, out TransformComponent? transform))
        {
            if (TryComp(cause, out BodyPartComponent? bodyPart) && bodyPart.Body is { } body)
                return body;

            if (TryComp(cause, out OrganComponent? organ) && organ.Body is { } organBody)
                return organBody;

            var parentUid = transform.ParentUid;
            // Body-owned containers also hold external gear, so only anatomy and implant containers count.
            if (TryComp(parentUid, out BodyComponent? bodyComponent)
                && ((bodyComponent.RootContainer is { } rootContainer
                        && rootContainer.Contains(cause))
                    || (TryComp(parentUid, out ImplantedComponent? implanted)
                        && implanted.ImplantContainer.Contains(cause))))
                return parentUid;

            if (parentUid == cause)
                break;

            cause = parentUid;
        }

        return null;
    }
}
