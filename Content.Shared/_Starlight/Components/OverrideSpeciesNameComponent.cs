using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class OverrideSpeciesNameComponent : Component
{
    /// <summary>
    /// A new species name should be provided.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string SpeciesName = "placeholder";
}
