using Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;
using Content.Shared.Botany.Components;
using Content.Shared.Botany.Systems;
using Content.Shared.EntityEffects;

namespace Content.Server._Starlight.EntityEffects.Effects.Xenobiology;

/// <inheritdoc cref="AdjustTray"/>
public sealed partial class AdjustTrayEntityEffectSystem : EntityEffectSystem<PlantTrayComponent, AdjustTray>
{
    [Dependency] private PlantTraySystem _tray = default!;

    protected override void Effect(Entity<PlantTrayComponent> entity, ref EntityEffectEvent<AdjustTray> args)
    {
        _tray.AdjustWeed(entity.AsNullable(), args.Effect.Weeds * args.Scale);
        _tray.AdjustPest(entity.AsNullable(), args.Effect.Pests * args.Scale);
    }
}
