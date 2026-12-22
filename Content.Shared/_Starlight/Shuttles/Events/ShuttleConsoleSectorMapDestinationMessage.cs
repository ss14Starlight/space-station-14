using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Shuttles.Events;

[Serializable, NetSerializable]
public sealed class ShuttleConsoleSectorMapDestinationMessage : BoundUserInterfaceMessage
{
    public NetEntity Destination;
}
