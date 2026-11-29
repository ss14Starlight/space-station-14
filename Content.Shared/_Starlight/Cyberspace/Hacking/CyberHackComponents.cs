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

    /// <summary>
    /// Hack cooldown started on the hacker when this hack ends, however it ends.
    /// </summary>
    [DataField]
    public TimeSpan Cooldown;
}

/// <summary>
/// The target was hacked recently and cannot be hacked again until <see cref="EndTime"/>.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CyberHackedComponent : Component
{
    [DataField, AutoPausedField]
    public TimeSpan EndTime;

    /// <summary>
    /// The hack that was applied, so the AI can undo it.
    /// </summary>
    [DataField]
    public ProtoId<CyberHackPrototype>? Hack;

    /// <summary>
    /// False once the AI undid the hack. The target stays on cooldown anyway.
    /// </summary>
    [DataField]
    public bool Active = true;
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
    public HashSet<ProtoId<CyberHackPrototype>> UnlockedHacks = new();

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

    /// <summary>
    /// Set by an AI counter-hack: hacks are slower and every action pings the AI until then.
    /// </summary>
    [DataField]
    public TimeSpan ExposedUntil;

    /// <summary>
    /// Devices currently infected by this rig.
    /// </summary>
    [DataField]
    public List<EntityUid> Nodes = new();

    [DataField]
    public int MaxNodes = 3;

    /// <summary>
    /// Data each node pays every <see cref="PayoutInterval"/>.
    /// </summary>
    [DataField]
    public int PayoutPerNode = 1;

    [DataField]
    public TimeSpan PayoutInterval = TimeSpan.FromSeconds(30);

    [ViewVariables]
    public int NextJumpIndex;
}

/// <summary>
/// On the hacker body: no new hack can be started until <see cref="EndTime"/>.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CyberHackCooldownComponent : Component
{
    [DataField, AutoPausedField]
    public TimeSpan EndTime;
}

/// <summary>
/// A device infected by a rig. It pays the rig data over time, lets the hacker jump to it,
/// and warns the hacker when an AI eye snoops around it.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CyberInfectedComponent : Component
{
    [DataField]
    public EntityUid Rig;

    [DataField]
    public EntityUid? Marker;

    [DataField, AutoPausedField]
    public TimeSpan NextPayout;

    [DataField, AutoPausedField]
    public TimeSpan NextScanWarning;
}

/// <summary>
/// Jumps the hacker eye to the next infected node of its rig.
/// </summary>
public sealed partial class CyberNodeJumpActionEvent : Content.Shared.Actions.InstantActionEvent;

/// <summary>
/// Contracts a rig currently offers and their progress.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CyberContractsComponent : Component
{
    [DataField]
    public int Slots = 3;

    [DataField]
    public List<ActiveCyberContract> Active = new();

    /// <summary>
    /// When an empty slot gets a new contract.
    /// </summary>
    [DataField, AutoPausedField]
    public TimeSpan NextRoll;

    [DataField]
    public TimeSpan RollDelay = TimeSpan.FromSeconds(90);

    [DataField]
    public int Completed;
}

[DataDefinition]
public sealed partial class ActiveCyberContract
{
    [DataField]
    public ProtoId<Contracts.CyberContractPrototype> Contract;

    [DataField]
    public float Progress;
}
