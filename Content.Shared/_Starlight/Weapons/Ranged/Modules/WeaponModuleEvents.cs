using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Weapons.Ranged.Modules;

/// <summary>
/// Attaching a module by hand. Target is the weapon, used is the module.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class WeaponModuleInstallDoAfterEvent : DoAfterEvent
{
    [DataField]
    public NetEntity Holder;

    [DataField]
    public string SlotId = string.Empty;

    private WeaponModuleInstallDoAfterEvent()
    {
    }

    public WeaponModuleInstallDoAfterEvent(NetEntity holder, string slotId)
    {
        Holder = holder;
        SlotId = slotId;
    }

    public override DoAfterEvent Clone() => this;
}

/// <summary>
/// Detaching a module by hand. Target is the weapon, used is the module.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class WeaponModuleRemoveDoAfterEvent : SimpleDoAfterEvent
{
}

/// <summary>
/// Raised on the root weapon after its module tree changed and stats were recomputed.
/// </summary>
[ByRefEvent]
public readonly record struct WeaponModulesChangedEvent;
