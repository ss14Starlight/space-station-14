using Content.Shared.Tag;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Content.Server.NPC;
using Content.Server.NPC.HTN.Preconditions;
using Content.Server.NPC.HTN.PrimitiveTasks;
using Content.Server.NPC.HTN;

namespace Content.Server._Starlight.NPC.HTN.Preconditions;

/// <summary>
/// Is any entity with the given tag within range of the owner.
/// </summary>
public sealed partial class NearTaggedEntityPrecondition : HTNPrecondition
{
    [Dependency] private IEntityManager _entManager = default!;
    private EntityLookupSystem _lookup = default!;
    private SharedTransformSystem _transform = default!;

    // Reused between calls. IsMet is synchronous and planning runs on the main thread, so calls never overlap.
    private readonly HashSet<Entity<IComponent>> _candidates = new();

    [DataField("tag", required: true)]
    public ProtoId<TagPrototype> Tag;

    [DataField("range", required: true)]
    public float Range;

    [DataField]
    public bool Invert;

    public override void Initialize(IEntitySystemManager sysManager)
    {
        base.Initialize(sysManager);
        _lookup = sysManager.GetEntitySystem<EntityLookupSystem>();
        _transform = sysManager.GetEntitySystem<SharedTransformSystem>();
    }

    public override bool IsMet(NPCBlackboard blackboard)
    {
        if (!blackboard.TryGetValue<EntityCoordinates>(NPCBlackboard.OwnerCoordinates, out var coords, _entManager) ||
            !coords.IsValid(_entManager))
            return false;

        var near = false;

        _candidates.Clear();
        _lookup.GetEntitiesInRange(typeof(TagComponent), _transform.ToMapCoordinates(coords), Range, _candidates);

        foreach (var candidate in _candidates)
        {
            if (!_entManager.TryGetComponent<TagComponent>(candidate.Owner, out var tags) ||
                !tags.Tags.AsReadOnly().Contains(Tag))
                continue;

            if (!_transform.InRange(coords, _entManager.GetComponent<TransformComponent>(candidate.Owner).Coordinates, Range))
                continue;

            near = true;
            break;
        }

        _candidates.Clear();

        return near ^ Invert;
    }
}
