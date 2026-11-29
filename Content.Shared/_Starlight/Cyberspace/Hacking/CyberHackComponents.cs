using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Cyberspace.Hacking;

/// <summary>
/// On an eye that is channeling a hack. Networked so every cyber viewer can draw the link and the progress.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class CyberHackingComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid Target;

    [DataField, AutoNetworkedField]
    public ProtoId<CyberHackPrototype> Hack;

    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan StartTime;

    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan EndTime;

    /// <summary>
    /// The hack breaks when the eye drifts farther than this from the target.
    /// </summary>
    [DataField]
    public float MaxRange = 4f;
}

/// <summary>
/// The target was hacked recently and cannot be hacked again until <see cref="EndTime"/>.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CyberHackedComponent : Component
{
    [DataField, AutoPausedField]
    public TimeSpan EndTime;
}

/// <summary>
/// A hacked door that refuses to open until <see cref="EndTime"/>.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class CyberJammedDoorComponent : Component
{
    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan EndTime;
}

/// <summary>
/// Hacking rig (the netrunner bath). Holds what the hacker bought with data, so progress stays with the rig.
/// </summary>
[RegisterComponent]
public sealed partial class CyberRigComponent : Component
{
    [DataField]
    public List<EntProtoId> UnlockedActions = new();

    [DataField]
    public float IntegrityBonus;

    [DataField]
    public float RegenBonus;

    /// <summary>
    /// Fraction cut from hack durations, 0.25 means hacks are 25% shorter.
    /// </summary>
    [DataField]
    public float HackSpeedBonus;

    [DataField]
    public ProtoId<Content.Shared.Store.CurrencyPrototype> Currency = "CyberData";
}
