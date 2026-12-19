using Content.Shared.Paper;
using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Paper;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SignatureCopierComponent : Component
{
    [DataField, AutoNetworkedField]
    public StampDisplayInfo? Copied;
}
