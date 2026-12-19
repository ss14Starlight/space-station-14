using Content.Shared._Starlight.TacticalVisor;

namespace Content.Server._Starlight.TacticalVisor;

/// <summary>Squad membership belongs to the physical visor. The first visor stores the ordered roster.</summary>
[RegisterComponent]
public sealed partial class TacticalVisorLinkComponent : Component
{
    [DataField]
    public EntityUid Leader;

    [DataField]
    public List<EntityUid>? Members;

    /// <summary>Last immutable report shared by this roster's active receivers.</summary>
    public TacticalVisorContact[] LastContacts = [];

    [DataField]
    public TacticalVisorRole AssignedRole = TacticalVisorRole.Member;

    [DataField]
    public TacticalVisorFireteam Fireteam;

    public bool UsesFireteams => Fireteam != TacticalVisorFireteam.None;

    // A squad leader keeps their previous fireteam for when command changes hands.
    public TacticalVisorFireteam ActiveFireteam => Role == TacticalVisorRole.Captain ? TacticalVisorFireteam.None : Fireteam;

    // A console can give the roster holder a specialist role, even in a one-person squad.
    [DataField]
    public bool CommandVacant;

    public TacticalVisorRole Role => Members != null && !CommandVacant ? TacticalVisorRole.Captain : AssignedRole;

    /// <summary>Last ID read during pairing or while the visor was transmitting.</summary>
    [DataField]
    public string? RegisteredName;
}
