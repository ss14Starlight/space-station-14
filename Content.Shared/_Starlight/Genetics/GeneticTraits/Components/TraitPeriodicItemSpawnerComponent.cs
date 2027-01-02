using Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class TraitPeriodicItemSpawnerComponent : Component
{
    /// <summary>
    /// The time when the associated item collection is spawned. Once exceeded, the associated item collection is spawned and the timespan is incremented by the associated cooldown.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite), AutoNetworkedField, AutoPausedField]
    public Dictionary<ProtoId<SpawnCollectionPrototype>, TimeSpan> WhenNextSpawns = new();

    /// <summary>
    /// What collection to spawn. Note that the prototype is different from the instance. Usually the instance is scaled up by some factor.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public Dictionary<ProtoId<SpawnCollectionPrototype>, SpawnCollectionInstance> SpawnCollectionInstances = new();
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class SpawnCollectionInstance
{
    public List<SCPGroup> Groups;
    public TimeSpan Cooldown;

    /// <summary>
    /// Scales the amount of every item in whichever group is picked. Does not affect the group weights.
    /// </summary>
    public int Multiplier;

    public SpawnCollectionInstance(List<SCPGroup> groups, TimeSpan cooldown, int multiplier)
    {
        Groups = groups;
        Cooldown = cooldown;
        Multiplier = multiplier;
    }

    public SpawnCollectionInstance(SpawnCollectionPrototype proto, int multiplier) : this(proto.Groups, proto.Cooldown, multiplier) { }

    /// <summary>
    /// Combines two instances of the same collection. One group is still picked per spawn, with the multipliers added.
    /// </summary>
    public static SpawnCollectionInstance operator +(SpawnCollectionInstance left, SpawnCollectionInstance right) => new(left.Groups, left.Cooldown, left.Multiplier + right.Multiplier);
}
