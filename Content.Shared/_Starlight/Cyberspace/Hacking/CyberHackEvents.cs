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

    /// <summary>
    /// Time after a hack ends before the next one can start.
    /// </summary>
    [DataField]
    public TimeSpan HackCooldown = TimeSpan.FromSeconds(20);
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

    [DataField]
    public ProtoId<CyberHackPrototype>? Hack;

    [DataField]
    public int ExtraNodes;
}

/// <summary>
/// Server to the hacker: the target has several hacks, let the player pick one.
/// </summary>
[Serializable, NetSerializable]
public sealed class CyberHackChoiceRequestEvent(NetEntity target, List<string> hacks) : EntityEventArgs
{
    public readonly NetEntity Target = target;
    public readonly List<string> Hacks = hacks;
}

/// <summary>
/// Hacker to the server: the hack picked from the radial menu.
/// </summary>
[Serializable, NetSerializable]
public sealed class CyberHackChoiceMessage(NetEntity target, string hack) : EntityEventArgs
{
    public readonly NetEntity Target = target;
    public readonly string Hack = hack;
}

/// <summary>
/// AI store product event raised on the buyer (the AI brain).
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public sealed partial class CyberAiUpgradeEvent : EntityEventArgs
{
    [DataField]
    public EntProtoId? Action;

    [DataField]
    public float IntegrityBonus;

    [DataField]
    public float ComputeBonus;

    [DataField]
    public float ComputeRegenBonus;
}
