// ReSharper disable once CheckNamespace

namespace Content.Shared._FarHorizons.Silicons.HumanoidEMP;

public sealed partial class OrganEmpTargetComponent
{
    /// <summary>
    /// Far Horizons transfers 40% of arm/leg damage and 20% of hand/foot damage to body health.
    /// We're making it a configurable factor for how much damage transfers to the body since
    /// we don't have NuBody.
    /// </summary>
    [DataField]
    public float BodyDamageFactor = 1f;
}
