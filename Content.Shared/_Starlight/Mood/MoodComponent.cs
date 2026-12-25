using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Starlight.Mood;

/// <summary>
/// Gives an entity a mood: a value on a scale that is divided into <see cref="Levels"/>. The value drifts back to
/// <see cref="Baseline"/> over time. Read and change it through <see cref="MoodSystem"/>.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(MoodSystem))]
public sealed partial class MoodComponent : Component
{
    /// <summary>
    /// The moods on this entity's scale, in any order. The current mood is the one with the highest
    /// <see cref="MoodLevel.Min"/> that the value reaches.
    /// </summary>
    [DataField(required: true)]
    public List<MoodLevel> Levels = [];

    [DataField]
    public float MinValue = -100f;

    [DataField]
    public float MaxValue = 100f;

    /// <summary>
    /// The value the entity starts with and drifts back to.
    /// </summary>
    [DataField]
    public float Baseline;

    /// <summary>
    /// How far the value moves towards <see cref="Baseline"/> each second. 0 disables drifting.
    /// </summary>
    [DataField]
    public float DriftPerSecond;

    /// <summary>
    /// The value at <see cref="LastChangeTime"/>. This does not include drift since then, so use
    /// <see cref="MoodSystem.GetValue"/> to get the current value.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float LastValue;

    /// <summary>
    /// When <see cref="LastValue"/> was set.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan LastChangeTime;
}

/// <summary>
/// The section of a <see cref="MoodComponent"/>'s scale covered by a mood.
/// </summary>
[DataDefinition]
public sealed partial class MoodLevel
{
    [DataField(required: true)]
    public ProtoId<MoodPrototype> Mood;

    /// <summary>
    /// The lowest value at which this mood applies.
    /// </summary>
    [DataField(required: true)]
    public float Min;
}
