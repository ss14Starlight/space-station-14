namespace Content.Server._Starlight.Cloning.Components;

[RegisterComponent]
public sealed partial class ClonedBodyComponent : Component
{
    [ViewVariables]
    public NetEntity Original;
}
