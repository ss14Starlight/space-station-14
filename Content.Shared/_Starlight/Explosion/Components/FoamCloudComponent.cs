namespace Content.Shared._Starlight.Explosion.Components;

[RegisterComponent]
public sealed partial class FoamCloudComponent : Component
{
    /// <summary>
    /// Foam colour. Chemical foam takes the colour of its reagents instead.
    /// </summary>
    [DataField]
    public Color Color = Color.White;
}
