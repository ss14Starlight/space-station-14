using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Mood;

/// <summary>
/// A mood an entity can be in. Which value range each mood covers is up to the entity. See <see cref="MoodComponent"/>.
/// </summary>
[Prototype]
public sealed partial class MoodPrototype : IPrototype
{
    [ViewVariables, IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// The name of the mood.
    /// </summary>
    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// Shown when examining an entity in this mood. If null, nothing is shown.
    /// Receives the examined entity as $entity.
    /// </summary>
    [DataField]
    public LocId? ExamineText;
}
