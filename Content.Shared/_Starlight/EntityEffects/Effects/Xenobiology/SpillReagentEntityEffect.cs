using Content.Shared.Chemistry.Reagent;
using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;

/// <summary>
/// Creates a puddle of a reagent under the entity. The amount is multiplied by the scale, then rounded up
/// to the nearest hundredth of a unit.
/// </summary>
/// <inheritdoc cref="EntityEffect"/>
public sealed partial class SpillReagent : EntityEffectBase<SpillReagent>
{
    [DataField(required: true)]
    public ProtoId<ReagentPrototype> Reagent;

    [DataField]
    public float Quantity = 1f;
}
