using Content.Server.Stack;
using Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;
using Content.Shared.EntityEffects;

namespace Content.Server._Starlight.EntityEffects.Effects.Xenobiology;

/// <inheritdoc cref="SpawnAmount"/>
public sealed partial class SpawnAmountEntityEffectSystem : EntityEffectSystem<TransformComponent, SpawnAmount>
{
    [Dependency] private StackSystem _stack = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<SpawnAmount> args)
    {
        // The small addition keeps rounding errors from turning e.g. 2.9999998 into 2.
        var amount = (int) MathF.Floor((args.Effect.Amount * args.Scale) + 0.001f);
        amount -= amount % args.Effect.Multiple;
        if (amount > 0)
            _stack.SpawnMultipleNextToOrDrop(args.Effect.Entity, amount, entity);
    }
}
