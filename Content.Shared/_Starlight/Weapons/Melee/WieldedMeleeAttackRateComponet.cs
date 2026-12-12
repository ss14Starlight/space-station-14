namespace Content.Shared.Weapons.Melee.Components;

public sealed partial class BonusMeleeAttackRateComponent
{

    [DataField]
    public bool WieldedOnly; // Used to increase a stat only when the weapon is wielded.
}