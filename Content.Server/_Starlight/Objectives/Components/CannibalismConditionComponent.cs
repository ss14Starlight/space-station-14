using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Objectives.Components;

[RegisterComponent]
public sealed partial class CannibalismConditionComponent : Component
{
    public readonly HashSet<EntProtoId> EatenDishes = [];

    public readonly HashSet<EntityUid> EatenDonors = [];
}
