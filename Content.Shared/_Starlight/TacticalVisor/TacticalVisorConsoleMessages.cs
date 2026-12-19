using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.TacticalVisor;

[Serializable, NetSerializable]
public readonly record struct TacticalVisorConsoleRow(NetEntity Visor, int Number, string Name, int Squad,
    TacticalVisorSquad Unit, TacticalVisorRole Role, bool UsesFireteams, TacticalVisorFireteam Fireteam, bool Locked,
    TacticalVisorOfficer Officer);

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
public sealed class TacticalVisorMoveMessage(NetEntity visor, int fromSquad, int squad, int platoon = 1) : BoundUserInterfaceMessage
{
    public const int NewPlatoon = 0;
    public const int NewSquad = -1;
    public const int Unassigned = 0;
    public readonly Guid MoveId = Guid.NewGuid();
    public readonly NetEntity Visor = visor;
    public readonly int FromSquad = fromSquad;
    public readonly int Squad = squad;
    public readonly int Platoon = platoon;
}

[Serializable, NetSerializable]
public sealed class TacticalVisorLockMessage(NetEntity visor, int squad, bool locked) : BoundUserInterfaceMessage
{
    public readonly NetEntity Visor = visor;
    public readonly int Squad = squad;
    public readonly bool Locked = locked;
}

[Serializable, NetSerializable]
public sealed class TacticalVisorOfficerMessage(NetEntity visor, int squad, TacticalVisorOfficer officer) : BoundUserInterfaceMessage
{
    public readonly NetEntity Visor = visor;
    public readonly int Squad = squad;
    public readonly TacticalVisorOfficer Officer = officer;
}

[Serializable, NetSerializable]
public sealed class TacticalVisorReleaseMessage(NetEntity visor, int squad) : BoundUserInterfaceMessage
{
    public readonly NetEntity Visor = visor;
    public readonly int Squad = squad;
}
