using Robust.Shared.Serialization;

// ReSharper disable CheckNamespace
namespace Content.Shared.Shuttles.Components;

[Serializable, NetSerializable]
public enum ShuttleDampingMode : byte
{
    Cruise,
    Normal,
    Anchor,
}
