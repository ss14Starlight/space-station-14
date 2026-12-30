using System.Numerics;
using Content.Shared._Starlight.TacticalVisor;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Starlight.Blackstar;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class BlackstarFlareMapComponent : Component
{
    [DataField(required: true)]
    public EntProtoId<BlackstarAirstrikeComponent> Precision;

    [DataField(required: true)]
    public EntProtoId<BlackstarAirstrikeComponent> Moab;

    [DataField(required: true)]
    public EntProtoId<BlackstarAirstrikeComponent> Carpet;

    [DataField]
    public int MoabsRemaining = 2;

    [DataField]
    public int CarpetsRemaining = 1;

    [DataField]
    public TimeSpan PrecisionCooldown = TimeSpan.FromSeconds(210);

    [DataField]
    public TimeSpan MoabCooldown = TimeSpan.FromMinutes(5);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan PrecisionReadyAt;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan MoabReadyAt;

    [DataField]
    public Direction Approach = Direction.SouthWest;

    [DataField]
    public SoundSpecifier? OpenSound;

    [DataField]
    public SoundSpecifier? SelectSound;

    [DataField]
    public SoundSpecifier? AcknowledgeSound;
}

[RegisterComponent]
public sealed partial class BlackstarFlareMarkerComponent : Component;

[Serializable, NetSerializable]
public enum BlackstarFlareMapUiKey : byte
{
    Key,
}

// The marker can be far outside the client's PVS. Only the server resolves its ID.
[Serializable, NetSerializable]
public readonly record struct BlackstarFlareContact(NetEntity Id, Vector2 Position);

[Serializable, NetSerializable]
public readonly record struct BlackstarMapStructure(Vector2 Position, bool Solid);

[Serializable, NetSerializable]
public readonly record struct BlackstarMapImpact(Vector2 Position, float Radius, TimeSpan Time)
{
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(4);
}

[Serializable, NetSerializable]
public enum BlackstarStrikeKind : byte
{
    Precision,
    Moab,
    Carpet,
}

[Serializable, NetSerializable]
public readonly record struct BlackstarSupportStatus(int MoabsRemaining, int CarpetsRemaining,
    TimeSpan PrecisionReadyAt, TimeSpan MoabReadyAt);

[Serializable, NetSerializable]
public sealed class BlackstarFlareMapState(NetEntity? planet, Vector2 origin, bool visrOnline,
    List<TacticalVisorReport> visors, BlackstarSupportStatus support)
    : BoundUserInterfaceState
{
    public readonly BlackstarSupportStatus Support = support;
    public readonly NetEntity? Planet = planet;
    public readonly Vector2 Origin = origin;
    public readonly bool VisrOnline = visrOnline;
    public readonly List<TacticalVisorReport> Visors = visors;
    public readonly List<BlackstarFlareContact> Markers = [];
    public readonly List<BlackstarMapStructure> Structures = [];
    public readonly List<BlackstarMapImpact> Impacts = [];
}

[Serializable, NetSerializable]
public sealed class BlackstarFlareStrikeMessage(BlackstarFlareContact marker, BlackstarStrikeKind kind)
    : BoundUserInterfaceMessage
{
    public readonly BlackstarFlareContact Marker = marker;
    public readonly BlackstarStrikeKind Kind = kind;
}
