using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;

/// <summary>
/// Spawns one of an entity on the floor below this one, unless the same thing is already anchored there.
/// </summary>
/// <inheritdoc cref="EntityEffect"/>
public sealed partial class SpawnOnTile : EntityEffectBase<SpawnOnTile>
{
    [DataField(required: true)]
    public EntProtoId Entity;
}
