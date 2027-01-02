using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;

/// <summary>
/// Spawns an amount of an entity next to this one, using as few stacks as possible if it is stackable.
/// The amount is multiplied by the scale, then rounded down.
/// </summary>
/// <inheritdoc cref="EntityEffect"/>
public sealed partial class SpawnAmount : EntityEffectBase<SpawnAmount>
{
    [DataField(required: true)]
    public EntProtoId Entity;

    [DataField]
    public float Amount = 1f;

    /// <summary>
    /// The amount is rounded down to a multiple of this.
    /// </summary>
    [DataField]
    public int Multiple = 1;
}
