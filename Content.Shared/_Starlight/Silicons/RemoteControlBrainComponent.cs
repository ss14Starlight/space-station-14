using Content.Shared.DeviceLinking;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

// ReSharper disable CheckNamespace
namespace Content.Shared._Starlight.Silicons;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class RemoteControlBrainComponent : Component
{
    public static readonly ProtoId<SinkPortPrototype> ControllablePort = "RemoteControlControllable";

    [ViewVariables, DataField, AutoNetworkedField]
    public int Channel = -1;

    /// <summary>
    /// Only a player-controlled station AI may control this interface; other users can still view it.
    /// </summary>
    [DataField]
    public bool StationAiOnly;
}

public readonly record struct RemoteControlBrainChannelRegisteredEvent(EntityUid Brain, int Channel);

public readonly record struct RemoteControlBrainChannelUnregisteredEvent(EntityUid Brain, int Channel);

[Serializable, NetSerializable]
public enum RemoteControlBrainVisuals : byte
{
    Connected
}
