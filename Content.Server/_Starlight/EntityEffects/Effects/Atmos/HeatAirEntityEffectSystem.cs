using Content.Server.Atmos.EntitySystems;
using Content.Shared._Starlight.EntityEffects.Effects.Atmos;
using Content.Shared.Atmos;
using Content.Shared.EntityEffects;

namespace Content.Server._Starlight.EntityEffects.Effects.Atmos;

/// <inheritdoc cref="HeatAir"/>
public sealed partial class HeatAirEntityEffectSystem : EntityEffectSystem<TransformComponent, HeatAir>
{
    [Dependency] private AtmosphereSystem _atmosphere = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<HeatAir> args)
    {
        // A vacuum has nothing to heat.
        if (_atmosphere.GetTileMixture(entity.AsNullable(), excite: true) is { } tile && tile.TotalMoles > Atmospherics.GasMinMoles)
            tile.Temperature += args.Effect.Amount * args.Scale; // Limited to the highest temperature that gas can have
    }
}
