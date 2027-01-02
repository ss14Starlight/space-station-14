using Content.Server.NPC;
using Content.Server.NPC.HTN.Preconditions;
using Content.Shared._Starlight.Mood;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.NPC.HTN.Preconditions;

/// <summary>
/// True while the owner is in any of the given moods. Never true for an owner without a <see cref="MoodComponent"/>.
/// </summary>
public sealed partial class MoodPrecondition : HTNPrecondition
{
    [Dependency] private IEntityManager _entManager = default!;

    [DataField(required: true)]
    public HashSet<ProtoId<MoodPrototype>> Moods = [];

    public override bool IsMet(NPCBlackboard blackboard)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        return _entManager.System<MoodSystem>().GetMood(owner) is { } mood && Moods.Contains(mood);
    }
}
