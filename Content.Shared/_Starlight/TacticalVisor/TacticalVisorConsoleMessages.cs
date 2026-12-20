using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.TacticalVisor;

/// <summary>Tag and squad the operator selected. Registering the same visor again gives it a new tag.</summary>
[Serializable, NetSerializable]
public readonly record struct TacticalVisorRegistration(int Number, int Squad);

[Serializable, NetSerializable]
public readonly record struct TacticalVisorConsoleRow(NetEntity Visor, int Number, string Name, int Squad,
    TacticalVisorSquad Unit, TacticalVisorRole Role, bool UsesFireteams, TacticalVisorFireteam Fireteam, bool Locked,
    TacticalVisorOfficer Officer)
{
    public TacticalVisorRegistration Registration => new(Number, Squad);
}

[Serializable, NetSerializable]
public sealed class TacticalVisorRequestRosterMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class TacticalVisorRosterMessage(TacticalVisorConsoleRow[] rows, Dictionary<int, TacticalVisorSquad> squads,
    Guid lastMoveId = default) : BoundUserInterfaceMessage
{
    public readonly TacticalVisorConsoleRow[] Rows = rows;
    public readonly Dictionary<int, TacticalVisorSquad> Squads = squads;
    public readonly Guid LastMoveId = lastMoveId;
}

[Serializable, NetSerializable]
public sealed class TacticalVisorMoveMessage(NetEntity visor, TacticalVisorRegistration registration, int squad, int platoon = 1)
    : BoundUserInterfaceMessage
{
    public const int NewPlatoon = 0;
    public const int NewSquad = -1;
    public const int Unassigned = 0;
    public readonly Guid MoveId = Guid.NewGuid();
    public readonly NetEntity Visor = visor;
    public readonly TacticalVisorRegistration Registration = registration;
    public readonly int Squad = squad;
    public readonly int Platoon = platoon;
}

[Serializable, NetSerializable]
public sealed class TacticalVisorLockMessage(NetEntity visor, TacticalVisorRegistration registration, bool locked)
    : BoundUserInterfaceMessage
{
    public readonly NetEntity Visor = visor;
    public readonly TacticalVisorRegistration Registration = registration;
    public readonly bool Locked = locked;
}

[Serializable, NetSerializable]
public sealed class TacticalVisorOfficerMessage(NetEntity visor, TacticalVisorRegistration registration, TacticalVisorOfficer officer)
    : BoundUserInterfaceMessage
{
    public readonly NetEntity Visor = visor;
    public readonly TacticalVisorRegistration Registration = registration;
    public readonly TacticalVisorOfficer Officer = officer;
}

[Serializable, NetSerializable]
public sealed class TacticalVisorReleaseMessage(NetEntity visor, TacticalVisorRegistration registration) : BoundUserInterfaceMessage
{
    public readonly NetEntity Visor = visor;
    public readonly TacticalVisorRegistration Registration = registration;
}
