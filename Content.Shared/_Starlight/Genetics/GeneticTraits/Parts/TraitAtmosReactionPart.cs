using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared.Atmos;
using Content.Shared.Damage;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Parts;

/// <summary>
/// Makes the entity react to the atmosphere around it. A measurement of the atmosphere, either the amount of a gas, the
/// total pressure, or the radiation, must be in a range. The entity benefits while it is, and suffers while it is not.
/// All effects are multiplied by the trait's strength.
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public sealed partial class TraitAtmosReactionPart : IGeneticTraitSetup
{
    /// <summary>
    /// The gas to measure, in moles per tile. If null, the total pressure is measured instead, in kPa.
    /// </summary>
    [ViewVariables, DataField]
    public Gas? Gas;

    /// <summary>
    /// If true, the radiation that reaches the entity is measured instead, in rads per second.
    /// </summary>
    [ViewVariables, DataField]
    public bool Radiation;

    /// <summary>
    /// The lowest measurement that is in range.
    /// </summary>
    [ViewVariables, DataField]
    public float Min;

    /// <summary>
    /// The measurement at which the range ends. This value itself is out of range.
    /// </summary>
    [ViewVariables, DataField]
    public float Max = float.PositiveInfinity;

    /// <summary>
    /// How far the mood value rises each second while in range, and falls each second while out of range.
    /// </summary>
    [ViewVariables, DataField]
    public float Mood;

    /// <summary>
    /// How much damage, of any type, is healed each second while in range.
    /// </summary>
    [ViewVariables, DataField]
    public float Healing;

    /// <summary>
    /// The damage taken each second while out of range.
    /// </summary>
    [ViewVariables, DataField]
    public DamageSpecifier Damage = new();

    public void GeneticTraitSetup(EntityManager entityManager, EntityUid entityUid) => entityManager.EnsureComponent<TraitAtmosReactionComponent>(entityUid);
}
