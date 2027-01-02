using Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Parts;

/// <summary>
/// Multiplies the effects of another trait's <see cref="TraitAreaEffectPart"/>. Does nothing without that trait.
/// </summary>
[DataDefinition]
public sealed partial class TraitAreaStrengthPart : IGeneticTraitSetup
{
    /// <summary>
    /// The trait to multiply the effects of.
    /// </summary>
    [ViewVariables, DataField(required: true)]
    public ProtoId<GeneticTraitPrototype> Trait;

    /// <summary>
    /// What to multiply the effects by, whatever the strength of the trait with this part.
    /// </summary>
    [ViewVariables, DataField(required: true)]
    public float Multiplier;
}
