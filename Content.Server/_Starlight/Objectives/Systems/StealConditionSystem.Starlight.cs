using Content.Server._Starlight.Objectives.Systems;
using Content.Server.Objectives.Components;
using Content.Shared.Mind;
using Robust.Shared.Containers;

// ReSharper disable once CheckNamespace
namespace Content.Server.Objectives.Systems;

public sealed partial class StealConditionSystem
{
    [Dependency] private CommonObjectivesSystem _commonObjectives = default!;

    private void CountPartnerItems(Entity<MindComponent> mind, Entity<StealConditionComponent> condition,
        ref Stack<ContainerManagerComponent> containerStack, ref int count)
    {
        if (count >= condition.Comp.CollectionSize)
            return;

        foreach (var partner in _commonObjectives.GetOtherHolders((mind.Owner, mind.Comp), condition))
        {
            CountStolenItems(partner, condition, ref containerStack, ref count);
            if (count >= condition.Comp.CollectionSize)
                return;
        }
    }
}
