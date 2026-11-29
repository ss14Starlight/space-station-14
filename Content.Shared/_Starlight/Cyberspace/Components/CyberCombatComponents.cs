using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Cyberspace.Components;

/// <summary>
/// Projectile that turns towards <see cref="Target"/> after <see cref="HomingStart"/>.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CyberHomingComponent : Component
{
    [DataField]
    public EntityUid? Target;

    [DataField]
    public float Speed = 9f;

    /// <summary>
    /// Degrees per second the projectile can turn.
    /// </summary>
    [DataField]
    public float TurnRate = 300f;

    [DataField, AutoPausedField]
    public TimeSpan HomingStart;
}

/// <summary>
/// On an eye channeling a beam into <see cref="Target"/>. Networked so every cyber viewer sees the beam.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class CyberBeamComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid Target;

    [DataField, AutoNetworkedField]
    public CyberBeamKind Kind;

    [DataField, AutoPausedField]
    public TimeSpan EndTime;

    [DataField, AutoPausedField]
    public TimeSpan NextTick;

    [DataField]
    public float DamagePerSecond;

    [DataField]
    public float ComputePerSecond;

    [DataField]
    public float MaxRange = 10f;
}

[Serializable, NetSerializable]
public enum CyberBeamKind : byte
{
    /// <summary>
    /// Damaging antivirus beam.
    /// </summary>
    Attack,

    /// <summary>
    /// Trace beam, deals no damage and reports the hacker rig when it completes.
    /// </summary>
    Trace,
}

/// <summary>
/// Hidden mine. Bursts on the first hostile eye inside <see cref="TriggerRadius"/>.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CyberLogicBombComponent : Component
{
    [DataField]
    public CyberFaction Faction = CyberFaction.Neutral;

    [DataField]
    public float TriggerRadius = 1.5f;

    [DataField]
    public float BlastRadius = 2.5f;

    [DataField]
    public float Damage = 30f;

    [DataField]
    public TimeSpan RootDuration = TimeSpan.FromSeconds(1.5);

    /// <summary>
    /// The bomb arms a moment after being placed, so it cannot be dropped right on top of someone.
    /// </summary>
    [DataField, AutoPausedField]
    public TimeSpan ArmTime;

    [DataField]
    public EntProtoId? BlastEffect = "CyberEffectLogicBombBlast";
}

/// <summary>
/// On the AI brain: cyber upgrades bought in the AI store. Applied to every eye the AI gets.
/// </summary>
[RegisterComponent]
public sealed partial class CyberAiUpgradesComponent : Component
{
    [DataField]
    public float IntegrityBonus;

    [DataField]
    public List<EntProtoId> UnlockedActions = new();

    [ViewVariables]
    public Dictionary<EntProtoId, EntityUid> ActionEntities = new();
}

/// <summary>
/// Autonomous program living in the net: a hacker worm or an AI sentry.
/// It shoots hostile eyes in range; a worm also roams and infects devices for its rig when nothing is around.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CyberProgramComponent : Component
{
    [DataField]
    public float Range = 7f;

    [DataField]
    public EntProtoId Projectile;

    [DataField]
    public float ProjectileSpeed = 8f;

    [DataField]
    public TimeSpan FireInterval = TimeSpan.FromSeconds(1.5);

    [DataField, AutoPausedField]
    public TimeSpan NextFire;

    /// <summary>
    /// Zero for stationary programs like sentries.
    /// </summary>
    [DataField]
    public float MoveSpeed;

    /// <summary>
    /// Distance a moving program keeps from the eye it fights.
    /// </summary>
    [DataField]
    public float KeepDistance = 3f;

    /// <summary>
    /// Worms infect devices for this rig when they have nothing to shoot.
    /// </summary>
    [DataField]
    public bool InfectsDevices;

    [DataField]
    public EntityUid? Rig;

    /// <summary>
    /// Controller who deployed it, so its kills pay like the owner's own.
    /// </summary>
    [DataField]
    public EntityUid? Deployer;

    [DataField]
    public EntityUid? InfectTarget;
}
