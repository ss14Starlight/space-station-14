using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Shuttles.BUIStates;

[Serializable, NetSerializable]
public readonly record struct SectorMapDestination(
    NetEntity Destination,
    SectorCoordinate Coordinates,
    string Name,
    bool Authorized,
    bool IsGenerating);
