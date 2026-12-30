using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Xenobiology.Genetics;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Parts;

/// <summary>
/// Applies effects to a slime extract when it is filled with a reagent, which uses up the extract.
/// Only works on entities with <see cref="GeneticExtractComponent"/>.
/// </summary>
/// <remarks>
/// The scale of the effects is the trait's strength, multiplied by the units of reagent if
/// <see cref="ScaleWithReagent"/> is true.
/// </remarks>
[DataDefinition]
public sealed partial class TraitExtractReactionPart : IGeneticTraitSetup
{
    /// <summary>
    /// The reagent that causes the reaction.
    /// </summary>
    [ViewVariables, DataField(required: true)]
    public ProtoId<ReagentPrototype> Reagent;

    /// <summary>
    /// The least amount of the reagent that causes the reaction.
    /// </summary>
    [ViewVariables, DataField]
    public FixedPoint2 Minimum = 1;

    /// <summary>
    /// The amount of the reagent past which more of it does not make the effects any stronger.
    /// </summary>
    [ViewVariables, DataField]
    public FixedPoint2 Maximum = FixedPoint2.MaxValue;

    /// <summary>
    /// Whether the effects get stronger with more of the reagent.
    /// </summary>
    [ViewVariables, DataField]
    public bool ScaleWithReagent = true;

    /// <summary>
    /// The time between filling the extract and the effects. Taking the reagent back out before then stops the reaction.
    /// </summary>
    [ViewVariables, DataField]
    public TimeSpan Delay;

    [DataField(required: true)]
    public EntityEffect[] Effects = [];

    public void GeneticTraitSetup(EntityManager entityManager, EntityUid entityUid) => entityManager.EnsureComponent<TraitExtractReactionComponent>(entityUid);
}
