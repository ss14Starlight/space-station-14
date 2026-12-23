using Content.Shared._Starlight.Genetics.Components;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared.Interaction;

// ReSharper disable UseCollectionExpression

namespace Content.Shared._Starlight.Genetics.Systems;

public sealed partial class GeneSamplerSystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearance = null!;
    [Dependency] private SharedInteractionSystem _interactionSystem = null!;
    [Dependency] private IndividualGeneSystem _iGene = null!;
    [Dependency] private GenesSystem _genes = null!;

    [SubscribeLocalEvent]
    private void OnComponentShutdown(Entity<GeneSamplerComponent> ent, ref ComponentShutdown args)
    {
        foreach (var gene in ent.Comp.Genes)
            _iGene.ScheduleCleanup(gene);
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<GeneSamplerComponent> ent, ref MapInitEvent args) => StateChanged(ent);

    [SubscribeLocalEvent]
    private void OnAfterInteract(Entity<GeneSamplerComponent> entity, ref AfterInteractEvent args)
    {
        if (!args.Target.HasValue) return;
        var canReach = _interactionSystem.InRangeUnobstructed(args.User, args.Target.Value);
        if (!canReach) return;
        if (!TryComp<GenesComponent>(args.Target.Value, out var genesComponent)) return;

        if (entity.Comp.IsCurrentlySampling)
            FillGenes(entity, genesComponent.Genes);
        else
        {
            foreach (var gene in entity.Comp.Genes)
                _genes.InsertGene((args.Target.Value, genesComponent), gene);
            _genes.UpdateTraits((args.Target.Value, genesComponent));
            ClearGenes(entity);
        }
        args.Handled = true;
    }

    /// <summary>
    /// Sets the sampler's genes and prepares it for injecting.
    /// Prefer this to directly updating the component.
    /// Safe to be called repeatedly.
    /// </summary>
    /// <param name="entity">The gene sampler.</param>
    /// <param name="genes">The genes it will receive.</param>
    public void FillGenes(Entity<GeneSamplerComponent> entity, HashSet<EntityUid> genes)
    {
        DropGenes(entity);
        foreach (var gene in genes)
        {
            if (!HasComp<IndividualGeneComponent>(gene)) continue;
            entity.Comp.Genes.Add(gene);
        }
        entity.Comp.IsCurrentlySampling = false;
        StateChanged(entity);
    }

    /// <summary>
    /// Clears the sampler's genes and prepares it for sampling.
    /// Prefer this to directly updating the component.
    /// Safe to be called repeatedly.
    /// </summary>
    /// <param name="entity">The gene sampler.</param>
    public void ClearGenes(Entity<GeneSamplerComponent> entity)
    {
        DropGenes(entity);
        entity.Comp.IsCurrentlySampling = true;
        StateChanged(entity);
    }

    public void SetGene(Entity<GeneSamplerComponent> entity, Entity<IndividualGeneComponent?> gene)
    {
        if (!Resolve(gene, ref gene.Comp)) return;

        DropGenes(entity);
        entity.Comp.IsCurrentlySampling = false;
        entity.Comp.Genes.Add(gene);
        StateChanged(entity);
    }

    /// <summary>
    /// Forgets every gene in the sampler. The genes are shared, so they are not deleted; the cleanup timer deletes
    /// any that nothing else holds.
    /// </summary>
    private void DropGenes(Entity<GeneSamplerComponent> entity)
    {
        foreach (var gene in entity.Comp.Genes)
            _iGene.ScheduleCleanup(gene);
        entity.Comp.Genes.Clear();
    }

    private void StateChanged(Entity<GeneSamplerComponent> entity)
    {
        if (TryComp(entity.Owner, out AppearanceComponent? appearance))
            _appearance.SetData(entity.Owner, GeneSamplerVisuals.Signal, entity.Comp.IsCurrentlySampling, appearance);
        Dirty(entity);
    }
}
