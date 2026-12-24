using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Instruments;

[Serializable, NetSerializable]
public sealed class InstrumentStartRejectedEvent(NetEntity uid, TimeSpan retryDelay) : EntityEventArgs
{
    public NetEntity Uid { get; } = uid;
    public TimeSpan RetryDelay { get; } = retryDelay;
}
