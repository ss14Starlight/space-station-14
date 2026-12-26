using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Shuttles.Components;

[Serializable, NetSerializable]
public enum ShuttleDampingMode : byte
{
    Cruise,
    Normal,
    Anchor,
}
