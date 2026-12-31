using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;

/// <summary>
/// Replaces the entity with an amount of another, using as few stacks as possible if it is stackable.
/// The amount is multiplied by the scale, then rounded down.
/// </summary>
/// <inheritdoc cref="EntityEffect"/>
public sealed partial class ConvertInto : EntityEffectBase<ConvertInto>
{
    [DataField(required: true)]
    public EntProtoId Entity;

    [DataField]
    public float Amount = 1f;
}
