using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Cyberspace.Components;

/// <summary>
/// Trap zone in cyberspace. Hostile eyes inside are slowed and lose their cloak.
/// Absorbing projectiles is done by <see cref="CyberBarrierComponent"/> on the same entity.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CyberHoneypotComponent : Component
{
    [DataField]
    public float Radius = 2.5f;

    [DataField]
    public float SpeedMultiplier = 0.2f;

    [DataField]
    public CyberFaction Faction = CyberFaction.Neutral;

    [DataField, AutoPausedField]
    public TimeSpan NextUpdate;
}

/// <summary>
/// Short lived slow, refreshed while the eye stays inside a honeypot.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class CyberSlowedComponent : Component
{
    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan EndTime;

    [DataField, AutoNetworkedField]
    public float SpeedMultiplier = 1f;
}
