using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Components;

/// <summary>
/// Periodically applies effects to things around the entity.
/// Not networked, since the effects only happen on the server.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class TraitAreaEffectComponent : Component
{
    /// <summary>
    /// Every area effect from the entity's traits, along with the strength of the trait it came from, after any
    /// multipliers from other traits, and its total radius.
    /// </summary>
    [ViewVariables]
    public Dictionary<TraitAreaEffectPart, (float Strength, float Radius)> Effects = [];

    /// <summary>
    /// When each effect next happens.
    /// </summary>
    [ViewVariables, AutoPausedField]
    public Dictionary<TraitAreaEffectPart, TimeSpan> WhenNext = [];
}
