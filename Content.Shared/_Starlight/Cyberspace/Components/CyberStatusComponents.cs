using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Cyberspace.Components;

/// <summary>
/// Put on the controller (hacker body, AI brain, abductor) after its eye was disconnected.
/// Blocks entering cyberspace and using cyber abilities until <see cref="EndTime"/>.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class CyberLockoutComponent : Component
{
    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan EndTime;
}

/// <summary>
/// The eye cannot move until <see cref="EndTime"/>.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class CyberRootedComponent : Component
{
    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan EndTime;
}

/// <summary>
/// DDoS: the eye is slowed and loses integrity every second until <see cref="EndTime"/>.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class CyberOverloadComponent : Component
{
    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan EndTime;

    [DataField, AutoPausedField]
    public TimeSpan NextTick;

    [DataField]
    public float DamagePerSecond;

    [DataField, AutoNetworkedField]
    public float SpeedMultiplier = 1f;

    [DataField]
    public EntityUid? Source;
}

/// <summary>
/// The eye is moved to <see cref="Content.Shared.Eye.VisibilityFlags.NetCloak"/> and hidden from other factions until <see cref="EndTime"/>.
/// Using any other cyber ability breaks the cloak.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class CyberCloakComponent : Component
{
    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan EndTime;

    [DataField]
    public int OriginalLayer;
}

/// <summary>
/// Projectiles hitting the eye bounce back at the shooter until <see cref="EndTime"/>.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class CyberShieldComponent : Component
{
    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan EndTime;
}
