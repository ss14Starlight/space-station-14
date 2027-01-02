using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;
using Content.Shared.Radiation.Components;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Components;

/// <summary>
/// Makes an entity emit radiation because of its traits, through a <see cref="RadiationSourceComponent"/>.
/// Not networked, since only the server handles radiation.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class TraitRadioactiveComponent : Component
{
    /// <summary>
    /// Every source of radiation from the entity's traits, along with the strength of the trait it came from.
    /// </summary>
    [ViewVariables]
    public List<(TraitRadioactivePart Part, float Strength)> Sources = [];

    /// <summary>
    /// The time between checks of the conditions.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    [ViewVariables, AutoPausedField]
    public TimeSpan NextUpdate;
}
