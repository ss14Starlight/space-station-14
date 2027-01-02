using Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;
using Content.Shared.Botany.Components;
using Content.Shared.Botany.Systems;
using Content.Shared.EntityEffects;

namespace Content.Server._Starlight.EntityEffects.Effects.Xenobiology;

/// <inheritdoc cref="AdvanceGrowthStage"/>
public sealed partial class AdvanceGrowthStageEntityEffectSystem : EntityEffectSystem<PlantComponent, AdvanceGrowthStage>
{
    [Dependency] private PlantHarvestSystem _harvest = default!;
    [Dependency] private PlantHolderSystem _holder = default!;
    [Dependency] private PlantSystem _plant = default!;

    protected override void Effect(Entity<PlantComponent> entity, ref EntityEffectEvent<AdvanceGrowthStage> args)
    {
        if (!TryComp<PlantHolderComponent>(entity, out var holder) || holder.Dead || holder.Age >= entity.Comp.Maturation)
            return;

        // The small addition keeps rounding errors from turning e.g. 2.9999998 into 2.
        var stages = (int) MathF.Floor((args.Effect.Stages * args.Scale) + 0.001f);
        if (stages <= 0)
            return;

        var target = _plant.GetGrowthStageValue(entity.AsNullable()) + stages;
        while (holder.Age < entity.Comp.Maturation && _plant.GetGrowthStageValue(entity.AsNullable()) < target)
            _holder.AdjustsAge((entity, holder), 1);

        // Otherwise, the skipped growth would count towards the time that a grown plant takes to bear produce.
        _harvest.ResetHarvestProgress((entity, holder));
    }
}
