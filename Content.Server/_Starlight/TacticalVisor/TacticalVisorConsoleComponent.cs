using Content.Shared._Starlight.TacticalVisor;

namespace Content.Server._Starlight.TacticalVisor;

/// <summary>Tracks the visors registered at this console and the squads available for assignment.</summary>
[RegisterComponent]
public sealed partial class TacticalVisorConsoleComponent : Component
{
    [DataField]
    public List<EntityUid> Visors = [];

    [DataField]
    public int NextVisorNumber = 1;

    [DataField]
    public int NextSquadNumber = 1;

    // Keep a destination available even after its last wearer moves elsewhere.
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
    [DataField]
    public EntityUid Console;

    /// <summary>Registration number printed on the visor's tag.</summary>
    [DataField]
    public int Number;

    /// <summary>Console-wide squad ID. Zero means the visor is unassigned.</summary>
    [DataField]
    public int Squad;

    [DataField]
    public int Platoon = 1;

    /// <summary>Squad number shown on the HUD. Each platoon starts at one.</summary>
    [DataField]
    public int SquadNumber;

    public TacticalVisorSquad Unit => Squad == 0 ? default : new(Platoon, SquadNumber == 0 ? Squad : SquadNumber);

    [DataField]
    public bool Locked;

    [DataField]
    public TacticalVisorOfficer Officer;

    // Moving squads replaces the link component. Preserve the member's assignment across that change.
    [DataField]
    public TacticalVisorRole LastRole;

    [DataField]
    public TacticalVisorFireteam LastFireteam;

    [DataField]
    public string? LastWearer;
}
