using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Starlight.Speech.Components;

/// <summary>
/// Marks a Drakari speaker for the emote wheel. The server keeps the cooldown
/// on the speaker so rebinding the action cannot reset it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class DrakariRoarComponent : Component
{
    [DataField(required: true)]
    public TimeSpan Cooldown;

    [DataField]
    public float MinPitch = 1f;

    [DataField]
    public float MaxPitch = 1f;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextRoar;
}
