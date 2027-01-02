using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared.EntityConditions;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Parts;

/// <summary>
/// Makes the entity emit radiation.
/// </summary>
[DataDefinition]
public sealed partial class TraitRadioactivePart : IGeneticTraitSetup
{
    /// <summary>
    /// The radiation at the entity itself in rads per second, multiplied by the trait's strength.
    /// </summary>
    [ViewVariables, DataField(required: true)]
    public float Intensity;

    /// <summary>
    /// The entity only emits radiation while it meets all of these.
    /// </summary>
    [DataField]
    public EntityCondition[]? Conditions;

    public void GeneticTraitSetup(EntityManager entityManager, EntityUid entityUid) => entityManager.EnsureComponent<TraitRadioactiveComponent>(entityUid);
}
