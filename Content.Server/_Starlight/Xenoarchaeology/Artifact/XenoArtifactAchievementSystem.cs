using System.Linq;
using Content.Server._Starlight.Achievement;
using Content.Server.Xenoarchaeology.Artifact;
using Content.Shared.Xenoarchaeology.Artifact;
using Content.Shared.Xenoarchaeology.Artifact.Components;

namespace Content.Server._Starlight.Xenoarchaeology.Artifact;

public sealed partial class XenoArtifactAchievementSystem : EntitySystem
{
    [Dependency] private AchievementSystem _achievements = default!;
    [Dependency] private XenoArtifactSystem _artifact = default!;

    private const int AkashicTriggerCount = 8;

    private const float RewardRange = 10f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<XenoArtifactComponent, ArtifactNodeUnlockedEvent>(OnNodeUnlocked);
    }

    private void OnNodeUnlocked(Entity<XenoArtifactComponent> ent, ref ArtifactNodeUnlockedEvent args)
    {
        if (!IsAkashicFullyResearched((ent, ent.Comp)))
            return;

        _achievements.QueueUnlockAchievementForNearbyJobs(
            "akashic_records",
            Transform(ent).Coordinates,
            RewardRange,
            "Scientist",
            "ResearchAssistant",
            "ResearchDirector");
    }

    public bool IsAkashicFullyResearched(Entity<XenoArtifactComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp))
            return false;

        var nodes = _artifact.GetAllNodes((ent, ent.Comp)).ToList();

        return nodes.All(node => !node.Comp.Locked)
            && nodes.Any(node => _artifact.GetPredecessorNodes((ent, ent.Comp), node).Count + 1 >= AkashicTriggerCount);
    }
}
