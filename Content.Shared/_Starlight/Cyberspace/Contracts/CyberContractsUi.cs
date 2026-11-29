using Content.Shared.Actions;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Cyberspace.Contracts;

[Serializable, NetSerializable]
public enum CyberContractsUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class CyberContractEntry(string name, string description, float progress, float goal, int reward)
{
    public readonly string Name = name;
    public readonly string Description = description;
    public readonly float Progress = progress;
    public readonly float Goal = goal;
    public readonly int Reward = reward;
}

[Serializable, NetSerializable]
public sealed class CyberContractsBuiState(List<CyberContractEntry> contracts, int emptySlots, int secondsToNext, int completed) : BoundUserInterfaceState
{
    public readonly List<CyberContractEntry> Contracts = contracts;
    public readonly int EmptySlots = emptySlots;
    public readonly int SecondsToNext = secondsToNext;
    public readonly int Completed = completed;
}

/// <summary>
/// Opens the contract list of the rig the hacker is plugged into.
/// </summary>
public sealed partial class CyberOpenContractsActionEvent : InstantActionEvent;
