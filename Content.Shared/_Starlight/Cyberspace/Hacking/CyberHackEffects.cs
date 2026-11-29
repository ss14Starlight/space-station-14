using Content.Shared.Atmos.Monitor.Components;
using Content.Shared.Security;

namespace Content.Shared._Starlight.Cyberspace.Hacking;

/// <summary>
/// Data of what a hack does. The logic lives in the server cyberspace system, these classes only carry settings.
/// </summary>
[ImplicitDataDefinitionForInheritors]
public abstract partial class CyberHackEffect;

/// <summary>
/// Flips the APC main breaker to <see cref="Enable"/>: off to black out a room, on to help an agent out of one.
/// </summary>
public sealed partial class CyberHackApcBreakerEffect : CyberHackEffect
{
    [DataField]
    public bool Enable;
}

/// <summary>
/// Forces an air alarm into a mode and disables its auto mode so it stays there.
/// </summary>
public sealed partial class CyberHackAirAlarmEffect : CyberHackEffect
{
    [DataField]
    public AirAlarmMode Mode = AirAlarmMode.Panic;
}

/// <summary>
/// Closes a door and keeps it from opening for a while.
/// </summary>
public sealed partial class CyberHackJamDoorEffect : CyberHackEffect
{
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(60);
}

/// <summary>
/// Drops the airlock bolts.
/// </summary>
public sealed partial class CyberHackBoltEffect : CyberHackEffect;

/// <summary>
/// Moves money out of the bank account the cargo console is bound to.
/// </summary>
public sealed partial class CyberHackDrainAccountEffect : CyberHackEffect
{
    [DataField]
    public float Fraction = 0.25f;

    [DataField]
    public int Max = 2000;

    /// <summary>
    /// Extra data paid per this many stolen spesos, on top of the hack reward.
    /// </summary>
    [DataField]
    public int SpesosPerData = 100;
}

/// <summary>
/// Forges a security status in the target person's criminal record.
/// </summary>
public sealed partial class CyberHackSecurityStatusEffect : CyberHackEffect
{
    [DataField]
    public SecurityStatus Status = SecurityStatus.Wanted;

    [DataField]
    public LocId Reason = "cyberspace-hack-wanted-reason";
}

/// <summary>
/// Makes a vending machine free for everyone: no prices and no access check.
/// </summary>
public sealed partial class CyberHackVendorFreeEffect : CyberHackEffect;

/// <summary>
/// Spits a free item out of a vending machine, thrown hard at the nearest person if there is one.
/// </summary>
public sealed partial class CyberHackVendorShootEffect : CyberHackEffect
{
    [DataField]
    public float Range = 5f;

    [DataField]
    public float ThrowSpeed = 18f;
}

/// <summary>
/// Plants persistent malware: the device becomes a node of the rig's botnet until the AI cleans it.
/// </summary>
public sealed partial class CyberHackInfectEffect : CyberHackEffect;
