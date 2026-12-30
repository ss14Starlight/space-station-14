using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Blackstar;

[Serializable, NetSerializable]
public enum BlackstarConfirmationKey : byte
{
    Key,
}

// The client can approve the current request, never supply a replacement target.
[Serializable, NetSerializable]
public sealed class BlackstarConfirmationState(uint id, float radius, double seconds) : BoundUserInterfaceState
{
    public readonly uint Id = id;
    public readonly float Radius = radius;
    public readonly double Seconds = seconds;
}

[Serializable, NetSerializable]
public sealed class BlackstarConfirmMessage(uint id) : BoundUserInterfaceMessage
{
    public readonly uint Id = id;
}
