using Content.Shared._Starlight.Genetics.Components;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared._Starlight.Genetics.GeneticTraits;

namespace Content.Shared._Starlight.Genetics.Systems;

/// <summary>
/// Keeps the appearance data of entities with <see cref="GenomeColorComponent"/> matching their genome.
/// </summary>
public sealed partial class GenomeColorSystem : EntitySystem
{
    [Dependency] private GenesSystem _genes = null!;
    [Dependency] private SharedAppearanceSystem _appearance = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GenomeColorComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<GenomeColorComponent, UpdateTraitComponentsEvent>(OnUpdateTraits);
    }

    // Entities that spawn without any genes may never have their traits updated.
    private void OnMapInit(Entity<GenomeColorComponent> entity, ref MapInitEvent args) => UpdateColor(entity);

    /// <summary>
    /// Recolors the entity whenever its genome's traits are recomputed, whatever changed the genome.
    /// </summary>
    private void OnUpdateTraits(Entity<GenomeColorComponent> entity, ref UpdateTraitComponentsEvent args) => UpdateColor(entity);

    /// <summary>
    /// Sets the entity's color in its appearance data from its genome. The client visualizer applies it.
    /// </summary>
    private void UpdateColor(Entity<GenomeColorComponent> entity)
    {
        if (TryComp<GenesComponent>(entity, out var genes))
            _appearance.SetData(entity.Owner, GenomeColorVisuals.Color, _genes.GetGenomeColor((entity, genes)));
    }
}
