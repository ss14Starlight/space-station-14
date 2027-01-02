using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Components;

/// <summary>
/// Changes the entity's mood and health depending on the atmosphere around it.
/// Not networked, since only the server knows the atmosphere.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class TraitAtmosReactionComponent : Component
{
    /// <summary>
    /// Every reaction from the entity's traits, along with the strength of the trait it came from.
    /// </summary>
    [ViewVariables]
    public List<(TraitAtmosReactionPart Part, float Strength)> Reactions = [];

    /// <summary>
    /// The time between checks of the atmosphere. Does not change how strong the effects are over time.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(5);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUpdate;
}
