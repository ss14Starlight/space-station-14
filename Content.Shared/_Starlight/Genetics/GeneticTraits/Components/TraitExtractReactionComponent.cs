using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Components;

/// <summary>
/// Makes a slime extract react to the reagents in it, after which it is deleted.
/// Not networked, since the reactions only happen on the server.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class TraitExtractReactionComponent : Component
{
    /// <summary>
    /// Every reaction from the extract's traits, along with the strength of the trait it came from.
    /// </summary>
    [ViewVariables]
    public Dictionary<TraitExtractReactionPart, float> Reactions = [];

    /// <summary>
    /// The reactions that have been set off, and when each one happens.
    /// </summary>
    [ViewVariables, AutoPausedField]
    public Dictionary<TraitExtractReactionPart, TimeSpan> Pending = [];

    /// <summary>
    /// Whether any reaction has happened. No more can be set off, and the extract is deleted after those pending.
    /// </summary>
    [ViewVariables]
    public bool Spent;
}
