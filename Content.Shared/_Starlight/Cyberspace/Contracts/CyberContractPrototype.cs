using Content.Shared._Starlight.Cyberspace.Hacking;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Cyberspace.Contracts;

/// <summary>
/// A goal the hacker rig offers. Finishing it pays a lot of data, then a new contract rolls in.
/// </summary>
[Prototype]
public sealed partial class CyberContractPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Description;

    [DataField]
    public int Reward = 30;

    /// <summary>
    /// Relative chance to be rolled.
    /// </summary>
    [DataField]
    public float Weight = 1f;

    [DataField(required: true)]
    public CyberContractObjective Objective = default!;
}

[ImplicitDataDefinitionForInheritors]
public abstract partial class CyberContractObjective
{
    /// <summary>
    /// Progress needed to complete the contract.
    /// </summary>
    public abstract float Goal { get; }
}

/// <summary>
/// Finish any of these hacks this many times.
/// </summary>
public sealed partial class CyberContractHackObjective : CyberContractObjective
{
    [DataField(required: true)]
    public List<ProtoId<CyberHackPrototype>> Hacks = new();

    [DataField]
    public int Count = 3;

    public override float Goal => Count;
}

/// <summary>
/// Hold this many infected nodes at once for this long without losing them.
/// </summary>
public sealed partial class CyberContractNodesObjective : CyberContractObjective
{
    [DataField]
    public int Count = 3;

    [DataField]
    public TimeSpan Duration = TimeSpan.FromMinutes(3);

    public override float Goal => (float) Duration.TotalSeconds;
}

/// <summary>
/// Throw the station AI out of the net this many times.
/// </summary>
public sealed partial class CyberContractDisconnectObjective : CyberContractObjective
{
    [DataField]
    public int Count = 2;

    public override float Goal => Count;
}

/// <summary>
/// Siphon this many spesos out of station accounts.
/// </summary>
public sealed partial class CyberContractStealObjective : CyberContractObjective
{
    [DataField]
    public int Amount = 3000;

    public override float Goal => Amount;
}
