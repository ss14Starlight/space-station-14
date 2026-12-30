using Content.Shared.Atmos;
using Content.Shared.Database;
using Content.Shared.EntityEffects;

namespace Content.Shared._Starlight.EntityEffects.Effects.Atmos;

/// <summary>
/// Releases a mixture of gases onto the entity's tile. The amount of gas is multiplied by the scale.
/// Unlike creating gas and adding heat separately, this heats the tile by an amount that suits the gas.
/// </summary>
/// <inheritdoc cref="EntityEffect"/>
public sealed partial class ReleaseGas : EntityEffectBase<ReleaseGas>
{
    /// <summary>
    /// The gases, in moles.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<Gas, float> Gases = [];

    /// <summary>
    /// The temperature of the gases, in kelvin.
    /// </summary>
    [DataField]
    public float Temperature = Atmospherics.T20C;

    public override LogImpact? Impact => LogImpact.High;
}
