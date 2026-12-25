using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Shuttles.Events;

[Serializable, NetSerializable]
public sealed class ShuttleConsoleStarMapPointMessage : BoundUserInterfaceMessage
{
    public StarMapCoordinate Coordinates;
}
