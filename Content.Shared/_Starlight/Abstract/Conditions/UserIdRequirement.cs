using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.Abstract.Conditions;

public sealed partial class UserIdRequirement : BaseRequirement
{
    [DataField(required: true)]
    public NetUserId UserId;

    public override bool Check(IEntityManager entManager, ICommonSession? player, IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile, IReadOnlyDictionary<string, TimeSpan>? playTimes, out FormattedMessage reason)
    {
        reason = FormattedMessage.FromUnformatted(Loc.GetString("requirements-user-id"));
        return player != null && player.UserId == UserId;
    }
}
