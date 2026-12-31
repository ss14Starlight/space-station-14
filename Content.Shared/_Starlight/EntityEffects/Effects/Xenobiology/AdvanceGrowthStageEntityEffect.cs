using Content.Shared.EntityEffects;

namespace Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;

/// <summary>
/// Advances a living plant by a number of visible growth stages, until it is fully grown.
/// The number is multiplied by the scale, then rounded down.
/// </summary>
/// <inheritdoc cref="EntityEffect"/>
public sealed partial class AdvanceGrowthStage : EntityEffectBase<AdvanceGrowthStage>
{
    [DataField]
    public float Stages = 1f;
}
