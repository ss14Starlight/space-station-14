using Content.Shared._Starlight.TacticalVisor;

namespace Content.Client._Starlight.TacticalVisor;

internal static class TacticalVisorColors
{
    private static readonly Color Command = Color.FromHex("#F7CB75");
    private static readonly Color Fireteam = Color.FromHex("#C6A7F2");
    private static readonly Color Support = Color.FromHex("#82BDFF");
    private static readonly Color Frontline = Color.FromHex("#86DE98");
    private static readonly Color FireteamB = Color.FromHex("#FF777C");
    private static readonly Color Hurt = Color.FromHex("#FFA052");
    private static readonly Color Critical = Color.FromHex("#FFE45C");
    private static readonly Color Dead = Color.FromHex("#FF626B");

    /// <summary>Returns the role or fireteam color used when no health alert takes priority.</summary>
    public static Color ForRole(TacticalVisorRole? role, TacticalVisorFireteam team = TacticalVisorFireteam.None) => role switch
    {
        TacticalVisorRole.Captain => Command,
        TacticalVisorRole.Medic when team != TacticalVisorFireteam.None => Frontline,
        _ when team == TacticalVisorFireteam.A => Support,
        _ when team == TacticalVisorFireteam.B => FireteamB,
        TacticalVisorRole.FireteamLeader => Fireteam,
        TacticalVisorRole.Support or TacticalVisorRole.Medic => Support,
        TacticalVisorRole.Frontline => Frontline,
        _ => Color.White,
    };

    /// <summary>Maps the wearer's reported condition to its HUD color.</summary>
    public static Color ForCondition(TacticalVisorCondition condition) => condition switch
    {
        TacticalVisorCondition.Healthy => Frontline,
        TacticalVisorCondition.Hurt => Hurt,
        TacticalVisorCondition.Critical => Critical,
        TacticalVisorCondition.Dead => Dead,
        _ => Color.LightGray,
    };

    /// <summary>Highlights injuries in place of a squadmate's usual role color.</summary>
    public static Color ForOutline(TacticalVisorContact contact) => contact.Condition == TacticalVisorCondition.Healthy
        ? ForRole(contact.Role, contact.Fireteam) : ForCondition(contact.Condition);

    /// <summary>Keeps other squads white unless a health alert is active.</summary>
    public static Color ForOtherSquad(TacticalVisorCondition condition)
        => condition is TacticalVisorCondition.Healthy or TacticalVisorCondition.Unknown ? Color.White : ForCondition(condition);

    /// <summary>Colors roster names by condition, with role colors for healthy fireteam members.</summary>
    public static Color ForName(TacticalVisorContact contact)
        => contact.UsesFireteams ? ForOutline(contact) : ForCondition(contact.Condition);
}
