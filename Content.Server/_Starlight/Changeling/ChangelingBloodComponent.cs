using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Changeling;

/// <summary>
/// Replaces blood of the entity, so that changelings can be exposed by a blood test.
/// </summary>
[RegisterComponent]
public sealed partial class ChangelingBloodComponent : Component
{
    [DataField]
    public ProtoId<ReagentPrototype> Reagent = "BloodChangeling";
}
