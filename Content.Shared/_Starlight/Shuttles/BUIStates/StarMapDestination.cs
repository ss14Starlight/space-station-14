using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Shuttles.BUIStates;

[Serializable, NetSerializable]
public readonly record struct StarMapDestination(
    NetEntity Destination,
    StarMapCoordinate Coordinates,
    string Name,
    bool Authorized,
    bool IsGenerating);
