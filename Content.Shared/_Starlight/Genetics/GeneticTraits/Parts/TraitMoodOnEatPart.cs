using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Parts;

/// <summary>
/// Shifts the entity's mood each time it feeds on a mob.
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public sealed partial class TraitMoodOnEatPart : IGeneticTraitSetup
{
    /// <summary>
    /// How far to shift the mood value each time, multiplied by the trait's strength. Can be negative.
    /// </summary>
    [ViewVariables, DataField(required: true)]
    public float Amount;

    public void GeneticTraitSetup(EntityManager entityManager, EntityUid entityUid) => entityManager.EnsureComponent<TraitMoodOnEatComponent>(entityUid);
}
