using Content.Server.Atmos.EntitySystems;
using Content.Shared._Starlight.EntityEffects.Effects.Atmos;
using Content.Shared.Atmos;
using Content.Shared.EntityEffects;

namespace Content.Server._Starlight.EntityEffects.Effects.Atmos;

/// <inheritdoc cref="ReleaseGas"/>
public sealed partial class ReleaseGasEntityEffectSystem : EntityEffectSystem<TransformComponent, ReleaseGas>
{
    [Dependency] private AtmosphereSystem _atmosphere = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<ReleaseGas> args)
    {
        if (_atmosphere.GetTileMixture(entity.AsNullable(), excite: true) is not { } tile)
            return;

        var released = new GasMixture(tile.Volume) { Temperature = args.Effect.Temperature };
        foreach (var (gas, moles) in args.Effect.Gases)
            released.SetMoles(gas, moles * args.Scale);

        _atmosphere.Merge(tile, released);
    }
}
