// ReSharper disable CheckNamespace
namespace Content.Shared.Weapons.Melee;
public sealed partial class MeleeWeaponComponent : Component
{
    /// <summary>
    /// If true, the weapon must specifically be unequipped for it to be used.
    /// This will probably be rarely used, used for glove slapping.
    /// held in hand, not worn.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool MustBeUnEquippedToUse = false;
}
