using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Xenobiology.Genetics;

[RegisterComponent, NetworkedComponent]
public sealed partial class GeneticExtractComponent : Component
{
    /// <summary>
    /// The solution whose reagents set off the extract's traits.
    /// </summary>
    [DataField]
    public string Solution = "container";
}
