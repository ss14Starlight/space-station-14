// ReSharper disable CheckNamespace
namespace Content.Shared.Singularity.Components;

public sealed partial class SingularityDistortionComponent
{
    /// <summary>
    /// Reverses the direction of the singularity distortion effect.
    /// </summary>
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public bool InvertDistortion;
}
