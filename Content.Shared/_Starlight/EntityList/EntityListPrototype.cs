using System.Collections.Immutable;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.EntityList;

/// <summary>
/// Lists exact entity prototypes.
/// </summary>
[Prototype]
public sealed partial class EntityListPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public ImmutableList<EntProtoId> Entities { get; private set; } = ImmutableList<EntProtoId>.Empty;
}
