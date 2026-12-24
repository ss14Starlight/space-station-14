using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Shuttles.Events;

[Serializable, NetSerializable]
public sealed class IFFSetColorMessage : BoundUserInterfaceMessage
{
    public string ColorHex = string.Empty;
}
