using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Shuttles.Events;

[Serializable, NetSerializable]
public sealed class ShuttleConsoleDampingMessage : BoundUserInterfaceMessage
{
    public ShuttleDampingMode DampingMode;
}
