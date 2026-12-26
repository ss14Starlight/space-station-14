using Robust.Shared.GameStates;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Weapons.Ranged.Components;

public sealed partial class BallisticAmmoSelfRefillerComponent
{
    /// <summary>
    /// Extra time before ammo can refill after an EMP.
    /// If <see cref="AffectedByEmp"/> is enabled, add this to the pulse's duration.
    /// Otherwise, this is the entire refill delay from the EMP.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan EmpRefillExtraPause;
}
