using Content.Server.NPC.Queries.Considerations;
using Content.Shared.Damage.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.NPC.Queries.Considerations;

/// <summary>
/// 1 if the target's damage container supports the given damage type, otherwise 0. Ignores resistances.
/// </summary>
public sealed partial class TargetDamageableByCon : UtilityConsideration
{
    [DataField(required: true)]
    public ProtoId<DamageTypePrototype> DamageType;
}
