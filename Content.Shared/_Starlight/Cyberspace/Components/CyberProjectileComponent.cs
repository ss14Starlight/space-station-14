using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Cyberspace.Components;

/// <summary>
/// Projectile that only exists in cyberspace and damages <see cref="CyberIntegrityComponent"/>.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CyberProjectileComponent : Component
{
    [DataField]
    public float Damage = 12f;

    [DataField]
    public EntityUid? Shooter;

    [DataField]
    public CyberFaction Faction = CyberFaction.Neutral;

    [DataField]
    public EntProtoId? ImpactEffect;
}

/// <summary>
/// Absorbs cyber projectiles of other factions that touch its fixture (honeypot zones).
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CyberBarrierComponent : Component
{
    [DataField]
    public CyberFaction Faction = CyberFaction.Neutral;
}
