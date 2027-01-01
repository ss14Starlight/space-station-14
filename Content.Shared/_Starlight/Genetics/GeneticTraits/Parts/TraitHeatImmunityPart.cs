using Content.Shared._Starlight.Genetics.GeneticTraits.Components;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Parts;

/// <summary>
/// Keeps hot air and fire from hurting the entity. Does not help against cold, or against heat damage from weapons.
/// </summary>
[DataDefinition]
public sealed partial class TraitHeatImmunityPart : IGeneticTraitSetup
{
    public void GeneticTraitSetup(EntityManager entityManager, EntityUid entityUid) => entityManager.EnsureComponent<TraitHeatImmunityComponent>(entityUid);
}
