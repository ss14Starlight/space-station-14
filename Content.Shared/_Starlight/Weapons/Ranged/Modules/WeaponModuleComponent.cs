using Content.Shared.Damage;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.Weapons.Ranged.Modules;

[RegisterComponent, NetworkedComponent, Access(typeof(SharedWeaponModuleSystem))]
public sealed partial class WeaponModuleComponent : Component
{
    [DataField(required: true)]
    public ProtoId<WeaponModuleSlotTypePrototype> SlotType;

    /// <summary>
    /// Category like scope, grip, etc.
    /// </summary>
    [DataField]
    public string? Category;

    /// <summary>
    /// Only one module of this category may be on a weapon.
    /// </summary>
    [DataField]
    public bool Exclusive;

    /// <summary>
    /// Stat changes as fractions; positive is better. Negative values are drawbacks and are never capped or diminished.
    /// </summary>
    [DataField]
    public Dictionary<WeaponModuleStat, float> Modifiers = [];

    /// <summary>
    /// Bulk added to the weapon. Total mass above the receiver's <see cref="WeaponModuleSlotsComponent.FreeMass"/>
    /// worsens recoil, spread recovery and wield time.
    /// </summary>
    [DataField]
    public float Mass = 0.5f;

    [DataField]
    public WeaponModuleInstall Install = WeaponModuleInstall.Field;

    /// <summary>
    /// Seconds to attach or detach by hand, or at a workbench before its speed multiplier.
    /// </summary>
    [DataField]
    public float InstallTime = 2f;

    /// <summary>
    /// Slots this module adds on top of itself.
    /// </summary>
    [DataField]
    public List<WeaponModuleSlot> Slots = [];

    /// <summary>
    /// Camera offset towards the cursor, in tiles, while the weapon is held (wielded, if wieldable).
    /// The largest one on the weapon wins.
    /// </summary>
    [DataField]
    public float ScopeOffset;

    /// <summary>
    /// Replaces the gunshot sound (suppressors).
    /// </summary>
    [DataField]
    public SoundSpecifier? GunshotSound;

    /// <summary>
    /// Added to every projectile fired.
    /// </summary>
    [DataField]
    public DamageSpecifier? Damage;

    /// <summary>
    /// Restricts the weapons this module fits on, checked against the root weapon.
    /// </summary>
    [DataField]
    public EntityWhitelist? GunWhitelist;

    /// <summary>
    /// Layer drawn on the weapon sprite. Anchored at the state's centre.
    /// </summary>
    [DataField]
    public SpriteSpecifier.Rsi? Overlay;

    /// <summary>
    /// See <see cref="WeaponModuleOverlay.HeldState"/>.
    /// </summary>
    [DataField]
    public string? HeldOverlayState;

    /// <summary>
    /// A factory part drawn by the weapon's own sprite layer (see <see cref="WeaponModuleSlot.Layer"/>).
    /// </summary>
    [DataField]
    public bool UsesBaseLayer;

    /// <summary>
    /// Has a PointLight that the weapon's "toggle light" verb switches.
    /// </summary>
    [DataField]
    public bool Light;

    /// <summary>
    /// Projects a laser beam everyone can see while switched on.
    /// </summary>
    [DataField]
    public bool Laser;

    /// <summary>
    /// Added to the weapon's melee damage (bayonets).
    /// </summary>
    [DataField]
    public DamageSpecifier? MeleeDamage;
}
