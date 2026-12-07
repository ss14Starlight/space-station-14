// ReSharper disable once CheckNamespace
namespace Content.Server.Xenoarchaeology.Artifact.XAE.Components;

public sealed partial class XAEEmpInAreaComponent : Component
{
    /// <summary>
    /// Strength of the EMP pulse emitted when the artifact effect activates.
    /// </summary>
    [DataField] public int Strength = 1; // Far Horizons
}
