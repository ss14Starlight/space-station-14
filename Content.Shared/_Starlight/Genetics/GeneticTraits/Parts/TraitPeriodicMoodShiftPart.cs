using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Parts;

/// <summary>
/// Periodically shifts the entity's mood.
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public sealed partial class TraitPeriodicMoodShiftPart : IGeneticTraitSetup
{
    /// <summary>
    /// How far to shift the mood value each time, multiplied by the trait's strength. Can be negative.
    /// </summary>
    [ViewVariables, DataField(required: true)]
    public float Amount;

    /// <summary>
    /// The time between shifts.
    /// </summary>
    [ViewVariables, DataField(required: true)]
    public TimeSpan Cooldown;

    public void GeneticTraitSetup(EntityManager entityManager, EntityUid entityUid) => entityManager.EnsureComponent<TraitPeriodicMoodShiftComponent>(entityUid);
}
