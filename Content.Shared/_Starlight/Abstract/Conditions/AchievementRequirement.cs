using Content.Shared._Starlight.Achievement;
using Content.Shared.Preferences;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.Abstract.Conditions;

public sealed partial class AchievementRequirement : BaseRequirement
{
    [Dependency] private IPrototypeManager _protos = default!;

    [DataField(required: true)]
    public List<ProtoId<AchievementPrototype>> Achievements { get; private set; } = [];

    private string GetAchievmentRequired()
    {
        var names = new List<string>(Achievements.Count);
        foreach (var required in Achievements)
        {
            var requiredprototype = _protos.Index(required);
            if (requiredprototype.Hidden)
                names.Add(Loc.GetString("achievment-hidden"));
            else
                names.Add(Loc.GetString(requiredprototype.Name));
        }

        return Loc.GetString("achievment-required", ("achivements", string.Join(", ", names)));
    }

    public override bool Check(IEntityManager entManager, ICommonSession? player, IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile, IReadOnlyDictionary<string, TimeSpan>? playTimes, out FormattedMessage reason)
    {
        reason = FormattedMessage.FromUnformatted("Failed to build requirement, this is a bug.");
        if (_protos is null)
        {
            IoCManager.InjectDependencies(this);
            if (_protos is null) return false;
        }

        if (player == null) return false;

        reason = FormattedMessage.FromMarkupPermissive(GetAchievmentRequired());
        var achievements = entManager.System<SharedAchievementSystem>();

        foreach (var required in Achievements)
            if (!achievements.HasAchievementUnlockedAsync(player, required.Id).GetAwaiter().GetResult())
                return false;

        return true;
    }
}
