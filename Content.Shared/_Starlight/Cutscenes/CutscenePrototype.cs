using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.Cutscenes;

/// <summary>
/// A fullscreen cutscene made of video segments that are played one after another.
/// The last frame of the last segment stays on screen until the server ends the cutscene.
/// </summary>
[Prototype]
public sealed partial class CutscenePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public List<CutsceneSegment> Segments = new();
}

[DataDefinition]
public sealed partial class CutsceneSegment
{
    /// <summary>
    /// Path to an SLV video, see <see cref="Video.SlvVideoHeader"/>.
    /// </summary>
    [DataField(required: true)]
    public ResPath Video;

    /// <summary>
    /// How long the last frame stays on screen after the video ends.
    /// </summary>
    [DataField]
    public TimeSpan Hold = TimeSpan.Zero;

    /// <summary>
    /// Sound played when the segment starts.
    /// </summary>
    [DataField]
    public SoundSpecifier? Sound;

    /// <summary>
    /// Slow frames crossfade into the next one instead of switching at once. Meant for fades drawn with few frames,
    /// not for animations where a hard switch matters, like a countdown.
    /// </summary>
    [DataField]
    public bool Interpolate;
}
