using Content.Shared.Damage;
using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Cyberspace.Components;

/// <summary>
/// Hacker body heat. Abilities and running hacks heat the body up, the rig cools it down.
/// Hot bodies stop repairing their eye, overheated ones burn and cannot use abilities.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class CyberHeatComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Heat;

    [DataField, AutoNetworkedField]
    public float MaxHeat = 100f;

    /// <summary>
    /// From this heat the eye stops restoring integrity and the screen starts to glow red.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float ThrottleHeat = 70f;

    /// <summary>
    /// An overheated body unlocks its abilities again once it cools down to this heat.
    /// </summary>
    [DataField]
    public float RecoverHeat = 50f;

    [DataField, AutoNetworkedField]
    public bool Overheated;

    /// <summary>
    /// Heat lost per second while strapped into a rig.
    /// </summary>
    [DataField]
    public float RigCooling = 6f;

    /// <summary>
    /// Heat lost per second anywhere else.
    /// </summary>
    [DataField]
    public float PassiveCooling = 1f;

    /// <summary>
    /// Heat gained per second while a hack is running.
    /// </summary>
    [DataField]
    public float HackHeatPerSecond = 2f;

    /// <summary>
    /// Damage dealt to the body every second while overheated.
    /// </summary>
    [DataField]
    public DamageSpecifier OverheatDamage = new()
    {
        DamageDict = new() { { "Heat", 3 } },
    };

    [DataField, AutoPausedField]
    public TimeSpan NextTick;
}

/// <summary>
/// Station AI compute. Every cyber ability costs compute, which restores fast under camera coverage and slowly outside it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class CyberComputeComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Compute = 100f;

    [DataField, AutoNetworkedField]
    public float MaxCompute = 100f;

    [DataField]
    public float CoveredRegen = 8f;

    [DataField]
    public float UncoveredRegen = 2f;

    [DataField, AutoPausedField]
    public TimeSpan NextTick;
}

/// <summary>
/// Put on a cyber action. What using it costs the performer.
/// </summary>
[RegisterComponent]
public sealed partial class CyberActionCostComponent : Component
{
    [DataField]
    public float Heat;

    [DataField]
    public float Compute;
}
