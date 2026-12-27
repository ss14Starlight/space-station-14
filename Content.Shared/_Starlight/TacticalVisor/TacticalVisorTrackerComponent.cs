using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.TacticalVisor;

/// <summary>Private squad telemetry on the wearer of a powered visor.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true, fieldDeltas: true)]
public sealed partial class TacticalVisorTrackerComponent : Component
{
    public override bool SendOnlyToOwner => true;

    [AutoNetworkedField]
    public EntityUid Visor;

    /// <summary>Null for a field squad, an empty unit while awaiting console assignment.</summary>
    [AutoNetworkedField]
    public TacticalVisorSquad? ConsoleSquad;

    [AutoNetworkedField]
    public bool Jammed;

    [AutoNetworkedField]
    public TacticalVisorContact[] Contacts = [];

    /// <summary>Identification only. The client must already have the wearer's sprite and position.</summary>
    [AutoNetworkedField]
    public TacticalVisorMarker[] Markers = [];
}

[Serializable, NetSerializable]
public readonly record struct TacticalVisorMarker(NetEntity Wearer, TacticalVisorSquad Unit,
    TacticalVisorFireteam Fireteam, TacticalVisorOfficer Officer);

[Serializable, NetSerializable]
public enum TacticalVisorCondition : byte
{
    Unknown,
    Healthy,
    Hurt,
    Critical,
    Dead,
}

[Serializable, NetSerializable]
public readonly record struct TacticalVisorContact(NetEntity Visor, string Name, TacticalVisorRole Role,
    NetEntity? Wearer, MapCoordinates? Position, TacticalVisorCondition Condition, bool UsesFireteams,
    TacticalVisorFireteam Fireteam, bool Locked, TacticalVisorOfficer Officer)
{
    public bool Leader => Role == TacticalVisorRole.Captain;
}
