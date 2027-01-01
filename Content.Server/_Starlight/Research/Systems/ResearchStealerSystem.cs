using System.Linq;
using Content.Server.Objectives.Components;
using Content.Shared.Mind;
using Content.Shared.Research.Components;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Server.Research.Systems;

public sealed partial class ResearchStealerSystem
{
    [Dependency] private SharedMindSystem _mind = default!;

    private List<ProtoId<TechnologyPrototype>> GetStealableTechnologies(EntityUid user, TechnologyDatabaseComponent database)
    {
        if (!_mind.TryGetObjectiveComp<StealResearchConditionComponent>(user, out var objective))
            return database.UnlockedTechnologies.ToList();

        return database.UnlockedTechnologies
            .ExceptBy(objective.DownloadedNodes, tech => tech.Id)
            .ToList();
    }
}
