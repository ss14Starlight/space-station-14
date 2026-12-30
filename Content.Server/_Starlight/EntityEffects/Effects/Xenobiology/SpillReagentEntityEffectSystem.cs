using Content.Server.Fluids.EntitySystems;
using Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;
using Content.Shared.Chemistry.Components;
using Content.Shared.EntityEffects;

namespace Content.Server._Starlight.EntityEffects.Effects.Xenobiology;

/// <inheritdoc cref="SpillReagent"/>
public sealed partial class SpillReagentEntityEffectSystem : EntityEffectSystem<TransformComponent, SpillReagent>
{
    [Dependency] private PuddleSystem _puddle = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<SpillReagent> args) =>
        _puddle.TrySpillAt(entity, new Solution(args.Effect.Reagent, args.Effect.Quantity * args.Scale), out _, transformComponent: entity.Comp);
}
