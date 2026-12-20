using Content.Shared._Starlight.TacticalVisor;

namespace Content.Server._Starlight.TacticalVisor;

/// <summary>Squad membership belongs to the physical visor. The first visor stores the ordered roster.</summary>
[RegisterComponent]
public sealed partial class TacticalVisorLinkComponent : Component
{
    /// <summary>Visor that holds the roster, even when the squad has no commanding officer.</summary>
    [DataField]
    public EntityUid Leader;

    /// <summary>Ordered squad roster on the first visor. Other visors refer to it through <see cref="Leader"/>.</summary>
    [DataField]
    public List<EntityUid>? Members;

    /// <summary>Last immutable report shared by this roster's active receivers.</summary>
    public TacticalVisorContact[] LastContacts = [];

    /// <summary>Role the wearer has when they are not in command.</summary>
    [DataField]
    public TacticalVisorRole AssignedRole = TacticalVisorRole.Member;

    /// <summary>Stored fireteam, or None for a model without fireteams.</summary>
    [DataField]
    public TacticalVisorFireteam Fireteam;

    public bool UsesFireteams => Fireteam != TacticalVisorFireteam.None;

    // A squad leader keeps their previous fireteam for when command changes hands.
    public TacticalVisorFireteam ActiveFireteam => Role == TacticalVisorRole.Captain ? TacticalVisorFireteam.None : Fireteam;

    /// <summary>Lets the roster holder serve in a specialist role until the console assigns a leader.</summary>
    [DataField]
    public bool CommandVacant;

    public TacticalVisorRole Role => Members != null && !CommandVacant ? TacticalVisorRole.Captain : AssignedRole;

    /// <summary>Last ID read during pairing or while the visor was transmitting.</summary>
    [DataField]
    public string? RegisteredName;
}
