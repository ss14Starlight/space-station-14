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
    public float SpeedMultiplier = 0.15f;

    /// <summary>
    /// A hostile eye entering the zone for the first time is stuck in place this long.
    /// </summary>
    [DataField]
    public TimeSpan SnareDuration = TimeSpan.FromSeconds(1.5);

    [ViewVariables]
    public HashSet<EntityUid> Snared = new();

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
