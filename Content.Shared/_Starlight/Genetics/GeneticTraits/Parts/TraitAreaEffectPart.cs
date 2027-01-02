using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared.EntityEffects;
using Content.Shared.Whitelist;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Parts;

/// <summary>
/// Periodically applies effects to everything of some kind near the entity, or to the entity itself.
/// The scale of the effects is the trait's strength.
/// </summary>
[DataDefinition]
public sealed partial class TraitAreaEffectPart : IGeneticTraitSetup
{
    /// <summary>
    /// The time between effects.
    /// </summary>
    [ViewVariables, DataField(required: true)]
    public TimeSpan Cooldown;

    /// <summary>
    /// What to apply the effects to. If null, they are applied once to the entity with the trait instead.
    /// </summary>
    [ViewVariables, DataField]
    public EntityWhitelist? Targets;

    /// <summary>
    /// Never apply the effects to these.
    /// </summary>
    [ViewVariables, DataField]
    public EntityWhitelist? Ignored;

    /// <summary>
    /// How far away the targets can be, before anything else is added to it.
    /// </summary>
    [ViewVariables, DataField]
    public float Radius = 1f;

    /// <summary>
    /// Added to the radius, multiplied by the trait's strength. Also see <see cref="TraitAreaRadiusPart"/>.
    /// </summary>
    [ViewVariables, DataField]
    public float RadiusPerStrength;

    [DataField(required: true)]
    public EntityEffect[] Effects = [];

    public void GeneticTraitSetup(EntityManager entityManager, EntityUid entityUid) => entityManager.EnsureComponent<TraitAreaEffectComponent>(entityUid);
}
