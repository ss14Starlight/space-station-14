// ReSharper disable CheckNamespace
namespace Content.Shared.Singularity.Components;

public sealed partial class SingularityDistortionComponent
{
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public bool InvertDistortion;
}
