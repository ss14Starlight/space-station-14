using Content.Shared.Chemistry.Reagent;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;

/// <summary>
/// Creates a puddle of a reagent under the entity. The amount is multiplied by the scale.
/// </summary>
/// <inheritdoc cref="EntityEffect"/>
public sealed partial class SpillReagent : EntityEffectBase<SpillReagent>
{
    [DataField(required: true)]
    public ProtoId<ReagentPrototype> Reagent;

    [DataField]
    public FixedPoint2 Quantity = 1;
}
