using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Storage;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class StomachPouchComponent : Component
{
    /// <summary>
    /// The action entity stored in pouch and attached to its body to open stomach storage
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? ActionEntity;
}
