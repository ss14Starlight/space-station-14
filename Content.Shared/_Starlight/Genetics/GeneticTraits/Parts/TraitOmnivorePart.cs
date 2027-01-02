using Content.Shared._Starlight.Genetics.GeneticTraits.Components;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Parts;

/// <summary>
/// Lets a genetic slime eat produce, which gives as much nutrition as a bite of a mob.
/// </summary>
[DataDefinition]
public sealed partial class TraitOmnivorePart : IGeneticTraitSetup
{
    public void GeneticTraitSetup(EntityManager entityManager, EntityUid entityUid) => entityManager.EnsureComponent<TraitOmnivoreComponent>(entityUid);
}
