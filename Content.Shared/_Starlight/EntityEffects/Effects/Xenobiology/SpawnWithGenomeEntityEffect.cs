using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;

/// <summary>
/// Spawns a single entity that has the same genes as this one. Not affected by the scale.
/// </summary>
/// <inheritdoc cref="EntityEffect"/>
public sealed partial class SpawnWithGenome : EntityEffectBase<SpawnWithGenome>
{
    [DataField(required: true)]
    public EntProtoId Entity;
}
