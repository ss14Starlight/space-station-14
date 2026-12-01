using Content.Shared._NullLink;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.Abstract.Conditions;

public sealed partial class DiscordRolesRequirement : JobRequirement
{
    [Dependency] private IPrototypeManager _protos = default!;
    [Dependency] private ISharedNullLinkPlayerRolesReqManager _nulllinkPlayerRoles = default!;

    [DataField(required: true)]
    public ProtoId<RoleRequirementPrototype>? Requirement;

    public override bool Check(IEntityManager entManager, ICommonSession? player, IPrototypeManager protoManager,
        HumanoidCharacterProfile? profile, IReadOnlyDictionary<string, TimeSpan>? playTimes, out FormattedMessage reason)
    {
        reason = FormattedMessage.FromUnformatted("Failed to build requirement, this is a bug.");
        if (_protos is null || _nulllinkPlayerRoles is null)
        {
            IoCManager.InjectDependencies(this);
            if (_protos is null || _nulllinkPlayerRoles is null) return false;
        }
        
        if (!_protos.TryIndex(Requirement, out var roleReq))
            return false;
        
        reason = FormattedMessage.FromMarkupPermissive(
            Loc.GetString(
            "roles-req-any-role-required-fail",
            ("discord", Loc.GetString(roleReq.Discord)),
            ("roles", Loc.GetString(roleReq.RolesLoc)))
        );
        
        return Requirement is not null
               && player != null
               && _nulllinkPlayerRoles.IsAnyRole(player, roleReq.Roles);
    }
}
