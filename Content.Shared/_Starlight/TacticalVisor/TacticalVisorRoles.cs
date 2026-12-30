using System.Linq;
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
    PlatoonMedic,
}

/// <summary>Editable part of a member's assignment, shared by the console and the leader's visor.</summary>
public record struct TacticalVisorAssignment(TacticalVisorRole Role, TacticalVisorFireteam Fireteam)
{
    /// <summary>Applies an ordinary member order from either assignment menu.</summary>
    public bool TryApply(BoundUserInterfaceMessage order) => order switch
    {
        TacticalVisorAssignRoleMessage role => SetMemberRole(role.Role),
        TacticalVisorAssignFireteamMessage team => SetFireteam(team.Team),
        _ => false,
    };

    /// <summary>Changes a member's role without transferring command.</summary>
    private bool SetMemberRole(TacticalVisorRole role)
    {
        if (Role == TacticalVisorRole.Captain || Role == role
            || !TacticalVisorRoles.Assignable(Fireteam != TacticalVisorFireteam.None).Contains(role))
            return false;

        Role = role;
        return true;
    }

    /// <summary>Moves a fireteam member between A and B. Leaders have no active fireteam.</summary>
    private bool SetFireteam(TacticalVisorFireteam team)
    {
        if (Role == TacticalVisorRole.Captain || Fireteam == TacticalVisorFireteam.None || Fireteam == team
            || team is not (TacticalVisorFireteam.A or TacticalVisorFireteam.B))
            return false;

        Fireteam = team;
        return true;
    }
}

/// <summary>Platoon and squad numbers displayed to wearers. The console tracks a separate squad ID.</summary>
[DataRecord, Serializable, NetSerializable]
public readonly partial record struct TacticalVisorSquad(int Platoon, int Number)
{
    /// <summary>Formats the platoon and squad numbers with an optional fireteam suffix.</summary>
    public string Code(TacticalVisorFireteam team = TacticalVisorFireteam.None)
        => Loc.GetString("tactical-visor-unit-code", ("platoon", Platoon), ("squad", Number),
            ("team", team == TacticalVisorFireteam.None ? string.Empty : team.ToString()));

    /// <summary>A platoon appointment takes precedence over the squad and fireteam callsign.</summary>
    public string Designation(TacticalVisorFireteam team, TacticalVisorOfficer officer)
    {
        var code = officer switch
        {
            TacticalVisorOfficer.PlatoonCommander => "6",
            TacticalVisorOfficer.PlatoonSergeant => "7",
            TacticalVisorOfficer.PlatoonMedic => "7M",
            _ => null,
        };
        return code == null ? Code(team) : Loc.GetString("tactical-visor-officer-designation",
            ("platoon", Platoon), ("code", code), ("role", officer.GetName()));
    }
}

public static class TacticalVisorRoles
{
    private static readonly IReadOnlyList<TacticalVisorRole> FieldRoles =
        [TacticalVisorRole.Member, TacticalVisorRole.Frontline, TacticalVisorRole.Support, TacticalVisorRole.Medic,
            TacticalVisorRole.FireteamLeader];

    private static readonly IReadOnlyList<TacticalVisorRole> FireteamRoles =
        [TacticalVisorRole.Member, TacticalVisorRole.Medic, TacticalVisorRole.FireteamLeader];

    /// <summary>Member roles available on this model. Only the console can transfer command.</summary>
    public static IReadOnlyList<TacticalVisorRole> Assignable(bool usesFireteams) => usesFireteams ? FireteamRoles : FieldRoles;

    /// <summary>Returns the role title used in the model's assignment menu.</summary>
    public static string GetName(this TacticalVisorRole role, bool usesFireteams = false)
        => Loc.GetString("tactical-visor-role-name", ("role", RoleKey(role, usesFireteams)));

    /// <summary>Returns the short role label for the roster and nameplates.</summary>
    public static string GetBadge(this TacticalVisorRole role, bool usesFireteams = false)
        => Loc.GetString("tactical-visor-role-badge", ("role", RoleKey(role, usesFireteams)));

    private static string RoleKey(TacticalVisorRole role, bool usesFireteams)
        => usesFireteams && role == TacticalVisorRole.Captain ? "SquadLeader" : role.ToString();

    /// <summary>Returns the localized fireteam name for the assignment menu.</summary>
    public static string GetName(this TacticalVisorFireteam team)
        => Loc.GetString("tactical-visor-fireteam", ("team", team.ToString()));

    /// <summary>Returns the localized platoon appointment shown on the roster.</summary>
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
public sealed class TacticalVisorAssignRoleMessage(NetEntity visor, TacticalVisorRole role, TacticalVisorRegistration? registration = null)
    : BoundUserInterfaceMessage
{
    public readonly NetEntity Visor = visor;
    public readonly TacticalVisorRole Role = role;
    public readonly TacticalVisorRegistration? Registration = registration;
}

[Serializable, NetSerializable]
public sealed class TacticalVisorAssignFireteamMessage(NetEntity visor, TacticalVisorFireteam team, TacticalVisorRegistration? registration = null)
    : BoundUserInterfaceMessage
{
    public readonly NetEntity Visor = visor;
    public readonly TacticalVisorFireteam Team = team;
    public readonly TacticalVisorRegistration? Registration = registration;
}
