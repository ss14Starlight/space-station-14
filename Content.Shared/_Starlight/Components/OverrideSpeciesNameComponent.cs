using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class OverrideSpeciesNameComponent : Component
{
    /// <summary>
    /// A new species name should be provided.
    /// </summary>
    [DataField]
    public string SpeciesName = "placeholder";
}
