using Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Genetics.Genes.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GenesComponent : Component
{
    /// <summary>
    /// The list of genes that this entity currently has. Gene entities are shared: the same gene may be listed by
    /// many genomes, and is not deleted with any of them. See <see cref="Systems.IndividualGeneSystem.ScheduleCleanup"/>.
    /// Change it through <see cref="Systems.GenesSystem"/> so the cleanup timer stays informed.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public HashSet<EntityUid> Genes = [];

    /// <summary>
    /// The traits that can be pulled from to make a gene. Note that these do not have to apply to the entity in order
    /// to be a valid trait. This can be useful for "crossbreed" discoveries where a trait found by one method can be
    /// transplanted to another. Not needed for entities that never mutate, like slime extracts.
    /// </summary>
    [ViewVariables, AutoNetworkedField, DataField]
    public HashSet<ProtoId<GeneticTraitPrototype>> AvailableTraits = [];

    /// <summary>
    /// The classes of traits this genome can apply to an entity. If a trait has one of the classes in this set, it can
    /// be applied to the entity. See also <see cref="AbstractTraitPrototype"/>.
    /// </summary>
    [ViewVariables, AutoNetworkedField, DataField(required: true)]
    public HashSet<string> Classes = [];
}
