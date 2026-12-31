using Content.Shared.EntityEffects;

namespace Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;

/// <summary>
/// Adds weeds and pests to a plant tray, or removes them if negative. Multiplied by the scale.
/// Unlike <see cref="Content.Shared.EntityEffects.Effects.Botany.PlantAttributes.PlantAdjustWeeds"/>, this also works
/// on trays without a living plant.
/// </summary>
/// <inheritdoc cref="EntityEffect"/>
public sealed partial class AdjustTray : EntityEffectBase<AdjustTray>
{
    [DataField]
    public float Weeds;

    [DataField]
    public float Pests;
}
