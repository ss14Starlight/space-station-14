using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Kitchen;

/// <summary>
/// Makes cooking recipes treat this entity as another prototype.
/// </summary>
[RegisterComponent]
public sealed partial class CookingSubstituteComponent : Component
{
    [DataField(required: true)]
    public EntProtoId CountsAs;
}
