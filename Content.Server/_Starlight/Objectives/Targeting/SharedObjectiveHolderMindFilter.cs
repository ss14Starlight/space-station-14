using Content.Server._Starlight.Objectives.Systems;
using Content.Shared.Mind;
using Content.Shared.Mind.Filters;

namespace Content.Server._Starlight.Objectives.Targeting;

/// <summary>
/// Excludes anyone who already shares objectives with the selecting mind.
/// </summary>
public sealed partial class SharedObjectiveHolderMindFilter : MindFilter
{
    protected override bool ShouldRemove(Entity<MindComponent> mind, EntityUid? exclude, IEntityManager entMan) => exclude is { } owner && entMan.System<CommonObjectivesSystem>().SharesObjectivesWith(owner, mind);
}
