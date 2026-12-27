using Content.Shared.Actions;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Mechs;

public sealed partial class MechCycleEquipmentActionEvent : InstantActionEvent;

public sealed partial class MechEjectActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public sealed partial class MechEjectDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class MechInstallEquipmentDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class MechRemoveEquipmentDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Raised on equipment after it was installed into a mech.
/// </summary>
[ByRefEvent]
public readonly record struct MechEquipmentInstalledEvent(EntityUid Mech);

/// <summary>
/// Raised on equipment after it was removed from a mech.
/// </summary>
[ByRefEvent]
public readonly record struct MechEquipmentRemovedEvent(EntityUid Mech);

[Serializable, NetSerializable]
public enum MechVisuals : byte
{
    Powered,
}

[Serializable, NetSerializable]
public enum MechAssemblyVisuals : byte
{
    State,
}

[Serializable, NetSerializable]
public sealed partial class MechClampGrabDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Raised on server on entity hit by a mech drill.
/// </summary>
/// <param name="RockDamage">Damage that breaks rock which is mined by destruction instead of gathering.</param>
[ByRefEvent]
public record struct MechDrillHitEvent(EntityUid Mech, EntityUid Drill, int MineRadius, DamageSpecifier? RockDamage, bool Handled = false);

/// <summary>
/// Raised on server on an entity to check if a mech drill can mine it, without changing it.
/// </summary>
[ByRefEvent]
public record struct MechDrillCanMineEvent(bool CanMine = false);
