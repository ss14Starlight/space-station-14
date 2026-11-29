using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Cyberspace.Components;

/// <summary>
/// Health of a cyberspace eye. When it drops to zero the controller is thrown out of cyberspace.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class CyberIntegrityComponent : Component
{
    [DataField, AutoNetworkedField]
    public CyberFaction Faction = CyberFaction.Neutral;

    [DataField, AutoNetworkedField]
    public float MaxIntegrity = 100f;

    [DataField, AutoNetworkedField]
    public float Integrity = 100f;

    /// <summary>
    /// Integrity restored per second once <see cref="RegenDelay"/> has passed since the last hit.
    /// </summary>
    [DataField]
    public float RegenPerSecond = 4f;

    [DataField]
    public TimeSpan RegenDelay = TimeSpan.FromSeconds(6);

    [DataField, AutoPausedField]
    public TimeSpan LastDamageTime;

    [DataField, AutoPausedField]
    public TimeSpan NextRegen;

    /// <summary>
    /// Integrity already added on top of the prototype by AI store upgrades.
    /// </summary>
    [DataField]
    public float UpgradeBonus;

    /// <summary>
    /// How long the controller cannot enter cyberspace (or move the eye, for the AI) after a disconnect.
    /// </summary>
    [DataField]
    public TimeSpan LockoutDuration = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Shock damage dealt to the controller's body on disconnect. Zero disables the shock.
    /// </summary>
    [DataField]
    public int ShockDamage = 15;

    [DataField]
    public TimeSpan ShockStunDuration = TimeSpan.FromSeconds(4);

    [DataField]
    public EntProtoId? HitEffect = "CyberEffectHit";

    [DataField]
    public EntProtoId? DisconnectEffect = "CyberEffectDisconnect";
}
