using Robust.Shared.GameStates;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Weapons.Ranged.Components;

public sealed partial class RechargeBasicEntityAmmoComponent
{
    /// <summary>
    /// How long to stop automatic recharge after an EMP. Zero means the recharge ignores EMPs.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan EmpRechargePause;
}
