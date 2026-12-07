// ReSharper disable once CheckNamespace

namespace Content.Shared._FarHorizons.Silicons.HumanoidEMP;
public sealed partial class HumanoidEMPComponent : Component
{

    /// <summary>
    /// Apply EMP damage and status effects even if the same pulse also shuts down the target's electronics.
    /// </summary>
    [DataField] public bool ApplyWhenDisabled;

}
