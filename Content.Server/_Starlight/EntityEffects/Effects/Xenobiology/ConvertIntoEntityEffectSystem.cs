using Content.Server.Stack;
using Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;
using Content.Shared.EntityEffects;

namespace Content.Server._Starlight.EntityEffects.Effects.Xenobiology;

/// <inheritdoc cref="ConvertInto"/>
public sealed partial class ConvertIntoEntityEffectSystem : EntityEffectSystem<TransformComponent, ConvertInto>
{
    [Dependency] private StackSystem _stack = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<ConvertInto> args)
    {
        // The small addition keeps rounding errors from turning e.g. 2.9999998 into 2.
        var amount = (int) MathF.Floor((args.Effect.Amount * args.Scale) + 0.001f);
        if (amount <= 0)
            return;

        _stack.SpawnMultipleNextToOrDrop(args.Effect.Entity, amount, entity);
        QueueDel(entity);
    }
}
