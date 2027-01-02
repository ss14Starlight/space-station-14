using Content.Server.NPC;
using Content.Server.NPC.HTN;
using Content.Server.NPC.HTN.PrimitiveTasks;
using Content.Shared._Starlight.Xenobiology.Genetics;
using Content.Shared.Interaction;

namespace Content.Server._Starlight.NPC.HTN.PrimitiveTasks.Operators.Xenobiology;

/// <summary>
/// Makes an omnivorous genetic slime eat the target, which must be produce.
/// </summary>
public sealed partial class EatProduceOperator : HTNOperator
{
    [Dependency] private IEntityManager _entManager = default!;

    [DataField]
    public string TargetKey = "Target";

    /// <summary>
    /// How close the target must be. A bit more than how close the slime moves to it.
    /// </summary>
    [DataField]
    public float Range = 2f;

    public override HTNOperatorStatus Update(NPCBlackboard blackboard, float frameTime)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        return blackboard.TryGetValue<EntityUid>(TargetKey, out var target, _entManager)
            && _entManager.TryGetComponent<GeneticSlimeComponent>(owner, out var slime)
            && _entManager.System<SharedInteractionSystem>().InRangeUnobstructed(owner, target, Range)
            && _entManager.System<GeneticSlimeSystem>().TryEatProduce((owner, slime), target)
                ? HTNOperatorStatus.Finished
                : HTNOperatorStatus.Failed;
    }

    public override void TaskShutdown(NPCBlackboard blackboard, HTNOperatorStatus status)
    {
        base.TaskShutdown(blackboard, status);
        blackboard.Remove<EntityUid>(TargetKey);
    }
}
