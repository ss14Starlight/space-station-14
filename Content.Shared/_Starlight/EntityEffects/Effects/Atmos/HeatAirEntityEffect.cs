using Content.Shared.EntityEffects;

namespace Content.Shared._Starlight.EntityEffects.Effects.Atmos;

/// <summary>
/// Raises the temperature of the air on the entity's tile, however much air there is. Multiplied by the scale.
/// </summary>
/// <inheritdoc cref="EntityEffect"/>
public sealed partial class HeatAir : EntityEffectBase<HeatAir>
{
    /// <summary>
    /// How much hotter the air gets, in kelvin.
    /// </summary>
    [DataField(required: true)]
    public float Amount;
}
