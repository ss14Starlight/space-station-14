using Content.Server.Stack;
using Content.Shared._Starlight.EntityEffects.Effects.EntitySpawning;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.EntityEffects;
using Robust.Shared.Network;

namespace Content.Server._Starlight.EntityEffects.Effects.EntitySpawning;

public sealed partial class SpawnStackEntityEntityEffectSystem : EntityEffectSystem<TransformComponent, SpawnStackEntity>
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private StackSystem _stack = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<SpawnStackEntity> args)
    {
        var quantity = args.Effect.Number * (int)Math.Floor(args.Scale);
        var proto = args.Effect.Entity;

        EntityUid target = entity.Owner;

        if (TryComp(entity, out ContainedSolutionComponent? contained) && HasComp<TransformComponent>(contained.Container))
            target = contained.Container;

        var spawned = _stack.SpawnMultipleNextToOrDrop(proto, quantity, target);

        foreach (var spawnedMat in spawned)
        {
            if (!TerminatingOrDeleted(spawnedMat))
                _stack.TryMergeToContacts(spawnedMat);
        }
    }
}
