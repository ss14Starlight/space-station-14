using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Cyberspace.Events;

/// <summary>
/// Sent to station AIs when something hostile happens in the net: a hack starts, a hostile ability is used.
/// </summary>
[Serializable, NetSerializable]
public sealed class CyberIntrusionPingEvent(NetCoordinates coordinates) : EntityEventArgs
{
    public readonly NetCoordinates Coordinates = coordinates;
}
