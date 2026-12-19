using Content.Shared.Tag;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Doors.Systems;

public abstract partial class SharedDoorSystem
{
    public static readonly ProtoId<TagPrototype> DecorativeDoorTag = "DecorativeDoor";
}
