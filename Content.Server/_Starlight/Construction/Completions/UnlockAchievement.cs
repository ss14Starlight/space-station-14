using Content.Server._Starlight.Achievement;
using Content.Shared.Construction;
using JetBrains.Annotations;

namespace Content.Server._Starlight.Construction.Completions;

/// <summary>
/// Unlocks an achievement for the player who completed the construction step.
/// </summary>
[UsedImplicitly]
[DataDefinition]
public sealed partial class UnlockAchievement : IGraphAction
{
    [DataField(required: true)]
    public string Achievement = string.Empty;

    public void PerformAction(EntityUid uid, EntityUid? userUid, IEntityManager entityManager)
    {
        if (userUid is not { } user)
            return;

        entityManager.System<AchievementSystem>().QueueUnlockAchievement(user, Achievement);
    }
}
