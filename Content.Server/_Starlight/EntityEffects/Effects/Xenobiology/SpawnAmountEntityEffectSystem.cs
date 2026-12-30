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
        var amount = (int) MathF.Floor(args.Effect.Amount * args.Scale);
        if (amount > 0)
            _stack.SpawnMultipleNextToOrDrop(args.Effect.Entity, amount, entity);
    }
}
