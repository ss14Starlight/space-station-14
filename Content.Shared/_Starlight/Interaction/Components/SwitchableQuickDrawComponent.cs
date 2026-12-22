using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Interaction.Components;

[RegisterComponent, NetworkedComponent]
[AutoGenerateComponentState]
public sealed partial class SwitchableQuickDrawComponent : Component
{
    [AutoNetworkedField]
    public bool ForceQuickDraw = true;
}
