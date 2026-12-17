using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Construction.Components;

[RegisterComponent]
public sealed partial class DesktopComputerBoardComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Prototype;
}
