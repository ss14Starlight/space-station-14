using Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared.EntityEffects;

namespace Content.Server._Starlight.EntityEffects.Effects.Xenobiology;

/// <inheritdoc cref="SpawnWithGenome"/>
public sealed partial class SpawnWithGenomeEntityEffectSystem : EntityEffectSystem<GenesComponent, SpawnWithGenome>
{
    [Dependency] private GenesSystem _genes = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    protected override void Effect(Entity<GenesComponent> entity, ref EntityEffectEvent<SpawnWithGenome> args)
    {
        // Not inside of whatever may be holding this entity.
        var spawned = SpawnAtPosition(args.Effect.Entity, _transform.GetMoverCoordinates(entity));
        var genes = EnsureComp<GenesComponent>(spawned);

        // This also replaces any genes the entity normally starts with.
        _genes.SetGenes((spawned, genes), entity.Comp.Genes);
        _genes.UpdateTraits((spawned, genes));
    }
}
