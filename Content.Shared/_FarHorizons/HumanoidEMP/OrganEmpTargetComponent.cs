using Content.Shared.Damage;

namespace Content.Shared._FarHorizons.Silicons.HumanoidEMP;

[RegisterComponent]
public sealed partial class OrganEmpTargetComponent : Component
{
    /// <summary>
    /// Damage from this part. Its body damage factor is applied before adding it to the body's base EMP damage.
    /// </summary>
    [DataField] public DamageSpecifier BaseDamage = new();

    /// <summary>
    /// Effects this part adds to the body at each pulse strength. All reached tiers contribute.
    /// </summary>
    [DataField] public Dictionary<int, HumanoidEMPEffect> Thresholds = [];
}
