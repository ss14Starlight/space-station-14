using Robust.Shared.Maths;
using Robust.Shared.Serialization;

// ReSharper disable CheckNamespace
namespace Content.Shared.Singularity.Components;

public sealed partial class ContainmentFieldComponent
{
    /// <summary>
    /// Time before a field without an active generator connection is removed.
    /// </summary>
    [DataField]
    public TimeSpan ConnectionTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// The generator that created this field segment.
    /// </summary>
    [DataField]
    public EntityUid? GeneratorUid;

    /// <summary>
    /// The direction of the generator connection this field segment belongs to.
    /// </summary>
    [DataField]
    public Direction FieldDirection = Direction.North;
}

/// <summary>
/// Visual data keys used by containment field segments.
/// </summary>
[Serializable, NetSerializable]
public enum ContainmentFieldVisuals : byte
{
    BreachResistant,
}
