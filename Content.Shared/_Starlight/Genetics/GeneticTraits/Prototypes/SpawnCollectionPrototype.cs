using Content.Shared.EntityConditions;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;

/// <summary>
/// A set of item groups that is spawned periodically. Each time the collection spawns, exactly one group is picked at
/// random by weight, and every item in that group is spawned.
/// </summary>
[Prototype("spawnCollection")]
public sealed partial class SpawnCollectionPrototype: IPrototype
{
    [ViewVariables, IdDataField]
    public string ID { get; private set; } = default!;

    [ViewVariables, DataField(required: true)]
    public List<SCPGroup> Groups = default!;

    [ViewVariables, DataField(required: true)]
    public TimeSpan Cooldown = default!;

    /// <summary>
    /// Conditions the spawning entity must meet. If any fails when a spawn is due, that spawn is skipped and the
    /// cooldown starts over.
    /// </summary>
    [DataField]
    public EntityCondition[]? Conditions;
}

/// <summary>
/// A group of items within a <see cref="SpawnCollectionPrototype"/> that are all spawned together.
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public sealed partial class SCPGroup
{
    /// <summary>
    /// How likely this group is to be picked, relative to the other groups in the collection. A group with weight 2 is
    /// picked twice as often as a group with weight 1. Groups with a weight of 0 or less are never picked.
    /// </summary>
    [DataField]
    public float Weight = 1f;

    /// <summary>
    /// The items to spawn when this group is picked. May be empty, for a chance of spawning nothing.
    /// </summary>
    [DataField(required: true)]
    public List<SCPEntry> Items = default!;
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class SCPEntry
{
    [DataField]
    public EntProtoId Id;

    [DataField]
    public int Amount;

    public SCPEntry(EntProtoId id, int amount)
    {
        Id = id;
        Amount = amount;
    }
}
