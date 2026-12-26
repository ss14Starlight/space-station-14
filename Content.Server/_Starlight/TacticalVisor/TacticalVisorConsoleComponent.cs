using Content.Shared._Starlight.TacticalVisor;

namespace Content.Server._Starlight.TacticalVisor;

/// <summary>Tracks the visors registered at this console and the squads available for assignment.</summary>
[RegisterComponent]
public sealed partial class TacticalVisorConsoleComponent : Component
{
    /// <summary>Visors registered here, including those awaiting a squad assignment.</summary>
    [DataField]
    public List<EntityUid> Visors = [];

    /// <summary>Tag number to give the next visor registered at this console.</summary>
    [DataField]
    public int NextVisorNumber = 1;

    /// <summary>Next unused squad ID across all platoons on this console.</summary>
    [DataField]
    public int NextSquadNumber = 1;

    /// <summary>Maps squad IDs to HUD designations. Empty squads remain available for transfers.</summary>
    [DataField]
    public Dictionary<int, TacticalVisorSquad> Squads = new();

    // Runtime snapshots are rebuilt from registrations after a map load.
    public TacticalVisorConsoleRow[] LastRoster = [];

    // Keep the last processed move per operator so a read-only refresh can recover a missed reply.
    public readonly Dictionary<EntityUid, Guid> LastMoveIds = new();

    public TacticalVisorMarker[] Markers = [];
}

/// <summary>The registration stays with the visor when it changes wearers.</summary>
[RegisterComponent]
public sealed partial class TacticalVisorRegistrationComponent : Component
{
    /// <summary>Console responsible for this visor's assignments.</summary>
    [DataField]
    public EntityUid Console;

    /// <summary>Registration number printed on the visor's tag.</summary>
    [DataField]
    public int Number;

    /// <summary>Console-wide squad ID. Zero means the visor is unassigned.</summary>
    [DataField]
    public int Squad;

    /// <summary>Distinguishes successive assignments to the same squad under one registration tag.</summary>
    [DataField]
    public int TransferCount;

    public TacticalVisorRegistration Snapshot => new(Number, Squad, TransferCount);

    /// <summary>Platoon number used in the visor's squad designation.</summary>
    [DataField]
    public int Platoon = 1;

    /// <summary>Squad number shown on the HUD. Each platoon starts at one.</summary>
    [DataField]
    public int SquadNumber;

    public TacticalVisorSquad Unit => Squad == 0 ? default : new(Platoon, SquadNumber == 0 ? Squad : SquadNumber);

    /// <summary>Reserves reassignment and release for the registered console.</summary>
    [DataField]
    public bool Locked;

    /// <summary>Platoon appointment shown alongside the wearer's squad designation.</summary>
    [DataField]
    public TacticalVisorOfficer Officer;

    /// <summary>Member role to restore when a transfer replaces the squad link.</summary>
    [DataField]
    public TacticalVisorRole LastRole;

    /// <summary>Fireteam to restore on the next squad link, including after a change of command.</summary>
    [DataField]
    public TacticalVisorFireteam LastFireteam;

    /// <summary>Last known ID name for the console roster while the visor is unworn.</summary>
    [DataField]
    public string? LastWearer;
}
