using System.Numerics;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Starlight.Blackstar;

/// <summary>
/// The action controller starts and stops targeting locally. Only a change of handset
/// or targeting mode needs to cross the network. The server chooses all eye settings.
/// </summary>
[Serializable, NetSerializable]
public sealed class BlackstarAimEvent(NetEntity? radio) : EntityEventArgs
{
    public readonly NetEntity? Radio = radio;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class BlackstarSpotterComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid Radio;

    public Vector2 PreviousZoom;
    public Vector2 AppliedZoom;
    public float PvsIncrease;
    public bool Aiming;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan WatchUntil;
}
