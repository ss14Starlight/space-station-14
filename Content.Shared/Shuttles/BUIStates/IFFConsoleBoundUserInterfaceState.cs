using Content.Shared.Shuttles.Components;
using Robust.Shared.Serialization;

namespace Content.Shared.Shuttles.BUIStates;

[Serializable, NetSerializable]
public sealed partial class IFFConsoleBoundUserInterfaceState : BoundUserInterfaceState // Starlight
{
    public IFFFlags AllowedFlags;
    public IFFFlags Flags;
}

[Serializable, NetSerializable]
public enum IFFConsoleUiKey : byte
{
    Key,
}
