using Content.Shared._Starlight.Genetics.GeneticTraits.Components;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Parts;

/// <summary>
/// Keeps the entity from taking any radiation damage.
/// </summary>
[DataDefinition]
public sealed partial class TraitRadiationImmunityPart : IGeneticTraitSetup
{
    public void GeneticTraitSetup(EntityManager entityManager, EntityUid entityUid) => entityManager.EnsureComponent<TraitRadiationImmunityComponent>(entityUid);
}
