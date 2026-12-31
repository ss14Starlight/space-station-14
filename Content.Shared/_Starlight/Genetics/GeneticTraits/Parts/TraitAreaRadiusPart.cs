using Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Parts;

/// <summary>
/// Increases the radius of another trait's <see cref="TraitAreaEffectPart"/>. Does nothing without that trait.
/// </summary>
[DataDefinition]
public sealed partial class TraitAreaRadiusPart : IGeneticTraitSetup
{
    /// <summary>
    /// The trait to increase the radius of.
    /// </summary>
    [ViewVariables, DataField(required: true)]
    public ProtoId<GeneticTraitPrototype> Trait;

    /// <summary>
    /// Added to the radius, multiplied by the strength of the trait with this part.
    /// </summary>
    [ViewVariables, DataField(required: true)]
    public float RadiusPerStrength;
}
