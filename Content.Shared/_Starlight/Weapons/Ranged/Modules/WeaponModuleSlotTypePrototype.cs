using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Weapons.Ranged.Modules;

[Prototype("weaponModuleSlot")]
public sealed partial class WeaponModuleSlotTypePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;
}
