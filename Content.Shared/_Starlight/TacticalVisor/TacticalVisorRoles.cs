using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.TacticalVisor;

[Serializable, NetSerializable]
public enum TacticalVisorRole : byte
{
    Member,
    Frontline,
    Support,
    Medic,
    Captain,
    FireteamLeader,
}

[Serializable, NetSerializable]
public enum TacticalVisorFireteam : byte
{
    None,
    A,
    B,
}

[Serializable, NetSerializable]
public enum TacticalVisorOfficer : byte
{
    None,
    PlatoonCommander,
    PlatoonSergeant,
}

[DataRecord, Serializable, NetSerializable]
public readonly partial record struct TacticalVisorSquad(int Platoon, int Number)
{
    public string Code(TacticalVisorFireteam team = TacticalVisorFireteam.None)
        => Loc.GetString("tactical-visor-unit-code", ("platoon", Platoon), ("squad", Number),
            ("team", team == TacticalVisorFireteam.None ? string.Empty : team.ToString()));

    public string Designation(TacticalVisorFireteam team, TacticalVisorOfficer officer)
    {
        var code = Code(team);
        return officer == TacticalVisorOfficer.None
            ? code
            : Loc.GetString("tactical-visor-position-role", ("unit", code), ("role", officer.GetName()));
    }
}

public static class TacticalVisorRoles
{
    // Only the administration console can transfer command.
    private static readonly IReadOnlyList<TacticalVisorRole> FieldRoles =
        [TacticalVisorRole.Member, TacticalVisorRole.Frontline, TacticalVisorRole.Support, TacticalVisorRole.Medic,
            TacticalVisorRole.FireteamLeader];

    private static readonly IReadOnlyList<TacticalVisorRole> FireteamRoles =
        [TacticalVisorRole.Member, TacticalVisorRole.Medic, TacticalVisorRole.FireteamLeader];

    public static IReadOnlyList<TacticalVisorRole> Assignable(bool usesFireteams) => usesFireteams ? FireteamRoles : FieldRoles;

    public static string GetName(this TacticalVisorRole role, bool usesFireteams = false)
        => Loc.GetString("tactical-visor-role-name", ("role", RoleKey(role, usesFireteams)));

    public static string GetBadge(this TacticalVisorRole role, bool usesFireteams = false)
        => Loc.GetString("tactical-visor-role-badge", ("role", RoleKey(role, usesFireteams)));

    private static string RoleKey(TacticalVisorRole role, bool usesFireteams)
        => usesFireteams && role == TacticalVisorRole.Captain ? "SquadLeader" : role.ToString();

    public static string GetName(this TacticalVisorFireteam team)
        => Loc.GetString("tactical-visor-fireteam", ("team", team.ToString()));

    public static string GetName(this TacticalVisorOfficer officer)
        => Loc.GetString("tactical-visor-officer", ("officer", officer.ToString()));
}

[Serializable, NetSerializable]
public enum TacticalVisorUiKey : byte
{
    Roles,
    Administration,
}

[Serializable, NetSerializable]
public sealed class TacticalVisorAssignRoleMessage(NetEntity visor, TacticalVisorRole role, int? squad = null) : BoundUserInterfaceMessage
{
    public readonly NetEntity Visor = visor;
    public readonly TacticalVisorRole Role = role;
    public readonly int? Squad = squad;
}

[Serializable, NetSerializable]
public sealed class TacticalVisorAssignFireteamMessage(NetEntity visor, TacticalVisorFireteam team, int? squad = null) : BoundUserInterfaceMessage
{
    public readonly NetEntity Visor = visor;
    public readonly TacticalVisorFireteam Team = team;
    public readonly int? Squad = squad;
}
