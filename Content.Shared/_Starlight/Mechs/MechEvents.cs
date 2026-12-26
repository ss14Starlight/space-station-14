using Content.Shared.Actions;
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

