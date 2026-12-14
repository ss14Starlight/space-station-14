using Content.Shared.Dataset;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Thaven;

/// <summary>
/// A template for a <see cref="ThavenMood"/>. Use <see cref="ThavenMood(ThavenMoodPrototype)"/>
/// or ThavenMoodsSystem.RollMood to get a mood instance from it.
/// </summary>
[Prototype]
public sealed partial class ThavenMoodPrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// A locale string of the mood name.
    /// </summary>
    [DataField(required: true)]
    public LocId MoodName;

    /// <summary>
    /// A locale string of the mood description.
    /// </summary>
    [DataField(required: true)]
    public LocId MoodDesc;

    /// <summary>
    /// A list of mood IDs that this mood will conflict with.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<ThavenMoodPrototype>> Conflicts = new();

    /// <summary>
    /// Extra mood variables that will be randomly chosen and provided
    /// for localizing <see cref="MoodName"/> and <see cref="MoodDesc"/>.
    /// </summary>
    [DataField("moodVars")]
    public Dictionary<string, ProtoId<DatasetPrototype>> MoodVarDatasets = new();

    /// <summary>
    /// If false, prevents the same variable from being rolled twice when rolling
    /// mood variables for this mood. Does not prevent the same mood variable
    /// from being present in other moods.
    /// </summary>
    [DataField]
    public bool AllowDuplicateMoodVars;
}
