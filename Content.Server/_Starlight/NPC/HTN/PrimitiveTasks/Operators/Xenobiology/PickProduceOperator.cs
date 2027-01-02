using System.Threading;
using System.Threading.Tasks;
using Content.Server.NPC;
using Content.Server.NPC.HTN.PrimitiveTasks;
using Content.Shared._Starlight.Xenobiology.Genetics;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Interaction;

namespace Content.Server._Starlight.NPC.HTN.PrimitiveTasks.Operators.Xenobiology;

/// <summary>
/// Finds the closest visible produce that a genetic slime could eat.
/// </summary>
public sealed partial class PickProduceOperator : HTNOperator
{
    [Dependency] private IEntityManager _entManager = default!;

    [DataField]
    public string TargetKey = "Target";

    [DataField]
    public string TargetCoordinatesKey = "TargetCoordinates";

    public override async Task<(bool Valid, Dictionary<string, object>? Effects)> Plan(NPCBlackboard blackboard,
        CancellationToken cancelToken)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        var range = blackboard.GetValueOrDefault<float>(blackboard.GetVisionRadiusKey(_entManager), _entManager);
        var slimes = _entManager.System<GeneticSlimeSystem>();
        var interaction = _entManager.System<SharedInteractionSystem>();
        var coords = _entManager.GetComponent<TransformComponent>(owner).Coordinates;

        var closest = float.MaxValue;
        EntityUid? target = null;
        foreach (var produce in _entManager.System<EntityLookupSystem>().GetEntitiesInRange<ProduceComponent>(coords, range))
        {
            var produceCoords = _entManager.GetComponent<TransformComponent>(produce).Coordinates;
            if (!coords.TryDistance(_entManager, produceCoords, out var distance)
                || distance >= closest
                || !slimes.IsEdibleProduce(produce)
                || !interaction.InRangeUnobstructed(owner, produce.Owner, range))
                continue;

            closest = distance;
            target = produce;
        }

        if (target == null)
            return (false, null);

        return (true, new Dictionary<string, object>
        {
            { TargetKey, target.Value },
            { TargetCoordinatesKey, _entManager.GetComponent<TransformComponent>(target.Value).Coordinates },
        });
    }
}
