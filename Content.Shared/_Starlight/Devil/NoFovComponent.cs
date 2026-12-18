namespace Content.Shared._Starlight.Devil;

[RegisterComponent]
public sealed partial class NoFovComponent : Component
{
    [DataField]
    public bool PreviousDrawFov = true;
}
