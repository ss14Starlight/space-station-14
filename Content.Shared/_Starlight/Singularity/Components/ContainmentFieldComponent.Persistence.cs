using Robust.Shared.Maths;
using Robust.Shared.Serialization;

// ReSharper disable CheckNamespace
namespace Content.Shared.Singularity.Components;

public sealed partial class ContainmentFieldComponent
{
    [DataField]
    public TimeSpan ConnectionTimeout = TimeSpan.FromSeconds(5);

    [DataField]
    public EntityUid? GeneratorUid;

    [DataField]
    public Direction FieldDirection = Direction.North;
}

[Serializable, NetSerializable]
public enum ContainmentFieldVisuals : byte
{
    BreachResistant,
}
