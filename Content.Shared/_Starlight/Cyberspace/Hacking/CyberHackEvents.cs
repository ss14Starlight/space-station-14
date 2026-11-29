using Content.Shared.Actions;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Cyberspace.Hacking;

/// <summary>
/// Starts hacking the device or person closest to the clicked point.
/// </summary>
public sealed partial class CyberHackActionEvent : WorldTargetActionEvent
{
    /// <summary>
    /// Max distance from the eye to the target when the hack starts.
    /// </summary>
    [DataField]
    public float Range = 3f;

    [DataField]
    public float PickRadius = 0.6f;
}

/// <summary>
/// Opens the store of the rig the hacker is plugged into.
/// </summary>
public sealed partial class CyberOpenRigStoreActionEvent : InstantActionEvent;

/// <summary>
/// Store product event raised on the buyer. Applies an upgrade to the rig the buyer is plugged into.
/// </summary>
// Store listings with this product event are sent to the client, so it must be net serializable.
[DataDefinition, Serializable, NetSerializable]
public sealed partial class CyberRigUpgradeEvent : EntityEventArgs
{
    [DataField]
    public EntProtoId? Action;

    [DataField]
    public float IntegrityBonus;

    [DataField]
    public float RegenBonus;

    [DataField]
    public float HackSpeedBonus;
}
