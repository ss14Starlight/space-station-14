using Content.Shared.Actions;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Cyberspace.Events;

/// <summary>
/// Fires a cyber projectile from the performer's eye towards the target.
/// </summary>
public sealed partial class CyberShootActionEvent : WorldTargetActionEvent
{
    [DataField(required: true)]
    public EntProtoId Projectile;

    [DataField]
    public float Speed = 14f;
}

/// <summary>
/// Area pulse around the performer's eye: damages enemy eyes and can reveal cloaked ones.
/// </summary>
public sealed partial class CyberPulseActionEvent : InstantActionEvent
{
    [DataField]
    public float Radius = 4f;

    [DataField]
    public float Damage = 20f;

    [DataField]
    public bool RevealCloaked = true;

    [DataField]
    public EntProtoId? Effect = "CyberEffectPulse";
}

/// <summary>
/// Base for abilities aimed at a single enemy eye near the clicked point.
/// </summary>
public abstract partial class CyberTargetedActionEvent : WorldTargetActionEvent
{
    /// <summary>
    /// Max distance from the performer's eye to the target eye.
    /// </summary>
    [DataField]
    public float Range = 8f;

    /// <summary>
    /// How far from the click an eye may be to still count as the target.
    /// </summary>
    [DataField]
    public float PickRadius = 1.25f;

    /// <summary>
    /// When set, only eyes of these factions can be targeted.
    /// </summary>
    [DataField]
    public List<CyberFaction>? TargetFactions;
}

/// <summary>
/// Quarantine: the target eye cannot move for a while.
/// </summary>
public sealed partial class CyberQuarantineActionEvent : CyberTargetedActionEvent
{
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(3);

    [DataField]
    public EntProtoId? Effect = "CyberEffectQuarantine";
}

/// <summary>
/// DDoS: the target eye is slowed and loses integrity over time.
/// </summary>
public sealed partial class CyberOverloadActionEvent : CyberTargetedActionEvent
{
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(5);

    [DataField]
    public float DamagePerSecond = 6f;

    [DataField]
    public float SpeedMultiplier = 0.4f;

    [DataField]
    public EntProtoId? Effect = "CyberEffectOverload";
}

/// <summary>
/// Forcefully disconnects the target eye without dealing damage or shocking its controller.
/// </summary>
public sealed partial class CyberDisconnectActionEvent : CyberTargetedActionEvent
{
    [DataField]
    public TimeSpan LockoutDuration = TimeSpan.FromSeconds(8);
}

/// <summary>
/// Deploys a honeypot zone at the target point: hostile eyes inside are slowed and exposed, hostile packets are absorbed.
/// </summary>
public sealed partial class CyberHoneypotActionEvent : WorldTargetActionEvent
{
    [DataField]
    public EntProtoId Zone = "CyberHoneypotZone";

    /// <summary>
    /// Max distance from the eye to the zone center. Farther clicks are pulled in.
    /// </summary>
    [DataField]
    public float Range = 6f;
}

/// <summary>
/// Hides the eye from other factions.
/// </summary>
public sealed partial class CyberCloakActionEvent : InstantActionEvent
{
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(12);

    [DataField]
    public EntProtoId? Effect = "CyberEffectCloak";
}

/// <summary>
/// Reflects incoming projectiles for a short time.
/// </summary>
public sealed partial class CyberShieldActionEvent : InstantActionEvent
{
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(3);

    [DataField]
    public EntProtoId? Effect = "CyberEffectShield";
}
