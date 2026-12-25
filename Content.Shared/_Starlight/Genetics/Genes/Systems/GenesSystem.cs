using System.Linq;
using Content.Shared._Starlight.Genetics.Components;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits;
using Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Genetics.Genes.Systems;

public sealed partial class GenesSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototypeManager = null!;
    [Dependency] private INetManager _net = null!;
    [Dependency] private IndividualGeneSystem _individualGene = null!;

    /// <summary>
    /// Genes are shared between genomes, so a genome going away never deletes them directly. Instead, each of its
    /// genes is handed to the cleanup timer, which only deletes genes no longer held by anything.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnComponentShutdown(Entity<GenesComponent> ent, ref ComponentShutdown args)
    {
        foreach (var gene in ent.Comp.Genes)
            _individualGene.ScheduleCleanup(gene);
    }

    public TraitDict GetTraitsFromEnumerable(IEnumerable<EntityUid> genes) => TraitDict.Combine(genes.Select(g =>
        !TryComp<IndividualGeneComponent>(g, out var comp) ? new TraitDict() : comp.Traits));

    public TraitDict GetTraits(params EntityUid[] genes) => GetTraitsFromEnumerable(genes);

    /// <summary>
    /// Every trait in the entity's genome, without the class or threshold filtering done by <see cref="UpdateTraits"/>.
    /// </summary>
    public TraitDict GetAllTraits(Entity<GenesComponent> ent) => GetTraitsFromEnumerable(ent.Comp.Genes);

    /// <summary>
    /// The color of the entity's whole genome. See <see cref="GeneticColor"/>.
    /// </summary>
    public Color GetGenomeColor(Entity<GenesComponent> ent) =>
        GeneticColor.FromTraits(GetAllTraits(ent),
            id => _prototypeManager.TryIndex<GeneticTraitPrototype>(id, out var proto) ? proto.Hue : null);

    /// <summary>
    /// Removes a gene from a genome. The gene itself is not deleted, since other genomes may share it; the cleanup
    /// timer deletes it later if nothing holds it.
    /// </summary>
    public void RemoveGene(Entity<GenesComponent> ent, EntityUid gene)
    {
        if (!ent.Comp.Genes.Remove(gene)) return;
        Dirty(ent);
        _individualGene.ScheduleCleanup(gene);
    }

    /// <summary>
    /// Replaces a genome's genes with the given ones. Genes that are dropped are not deleted, since other genomes
    /// may share them; the cleanup timer deletes them later if nothing holds them.
    /// </summary>
    public void SetGenes(Entity<GenesComponent> ent, IEnumerable<EntityUid> genes)
    {
        var newGenes = genes.ToHashSet();
        foreach (var old in ent.Comp.Genes.Where(g => !newGenes.Contains(g)).ToList())
            RemoveGene(ent, old);
        foreach (var gene in newGenes)
            InsertGene(ent, gene);
    }

    /// <summary>
    /// Adds a gene to a genome. The same gene entity may be in any number of genomes.
    /// </summary>
    public void InsertGene(Entity<GenesComponent> ent, EntityUid gene)
    {
        if (!ent.Comp.Genes.Add(gene)) return;
        Dirty(ent);
    }

    /// <summary>
    /// Changes a gene, then updates everything that holds it. See <see cref="IndividualGeneSystem.SetContents"/>.
    /// </summary>
    public void ModifyGene(Entity<IndividualGeneComponent> gene, string? name, string? sequence, TraitDict traits)
    {
        _individualGene.SetContents(gene, name, sequence, traits);

        // Updating traits adds and removes components, so finish looking for holders first.
        foreach (var holder in _individualGene.EnumerateHolders().Where(h => h.Genes.Contains(gene)).ToList())
        {
            if (TryComp<GenesComponent>(holder.Uid, out var genes) && holder.Kind == GeneHolderKind.Genome)
                UpdateTraits((holder.Uid, genes));
            else if (TryComp<GeneticsConsoleComponent>(holder.Uid, out var console))
                Dirty(holder.Uid, console); // refreshes the console's UI if it is open
        }
    }

    public void UpdateTraits(Entity<GenesComponent> entity)
    {
        var newTraits = GetTraitsFromEnumerable(entity.Comp.Genes);
        var traitsToSend = new TraitDict();
        foreach (var trait in newTraits.Traits)
        {
            if (!_prototypeManager.TryIndex<GeneticTraitPrototype>(trait.Key.Id, out var proto)) continue;
            if (traitsToSend.Traits.ContainsKey(trait.Key.Id))
                traitsToSend.Traits[trait.Key.Id] += trait.Value;
            else
                traitsToSend.Traits.Add(trait.Key.Id, trait.Value);
        }

        foreach (var tk in traitsToSend.Traits.Keys.ToList())
        {
            if (!_prototypeManager.TryIndex<GeneticTraitPrototype>(tk, out var proto)) continue;
            if (!entity.Comp.Classes.Intersect(proto.Classes).Any() || proto.Threshold > traitsToSend.Traits[tk])
            {
                traitsToSend.Traits.Remove(tk);
                continue;
            }

            foreach (var part in proto.Parts) part.GeneticTraitSetup(EntityManager, entity.Owner);
        }

        var ev = new UpdateTraitComponentsEvent(traitsToSend);
        RaiseLocalEvent(entity.Owner, ev);
    }
}
