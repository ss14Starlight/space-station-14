using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Atmos.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CanBeFirePattedComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool CanBeFirePatted = true;
}
