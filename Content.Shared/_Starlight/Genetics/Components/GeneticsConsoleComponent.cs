using System.Linq;
using Content.Shared._Starlight.Genetics.Genes.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Genetics.Components;

/// <summary>
/// A collection of traits known to the genetics console, along with an ordering players can adjust.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true), AutoGenerateComponentPause]
public sealed partial class GeneticsConsoleComponent : Component
{
    /// <summary>
    /// All genes known to the console, whether in the gene pool or staged as inputs. These are references to
    /// shared gene entities, not copies; the same gene may be in other consoles, samplers and genomes.
    /// </summary>
    [ViewVariables, AutoNetworkedField] public readonly HashSet<EntityUid> AllGenes = [];

    /// <summary>
    /// The genes staged as inputs: the genome that will be printed. Always a subset of <see cref="AllGenes"/>;
    /// the rest form the gene pool.
    /// </summary>
    [ViewVariables, AutoNetworkedField] public readonly HashSet<EntityUid> InputGenes = [];

    /// <summary>
    /// The genes in the gene pool: every known gene that is not staged as an input.
    /// </summary>
    public IEnumerable<EntityUid> GenePool => AllGenes.Where(gene => !InputGenes.Contains(gene));

    /// <summary>
    /// Sorting type index of the gene pool.
    /// </summary>
    [ViewVariables, AutoNetworkedField] public int GenePoolSortIndex;

    /// <summary>
    /// Sorting type index of the input pool.
    /// </summary>
    [ViewVariables, AutoNetworkedField] public int InputGenesSortIndex;

    /// <summary>
    /// Genes that will be populated on component startup.
    /// </summary>
    [DataField] public HashSet<ProtoId<SampleGenePrototype>> DefaultGenes = [];

    /// <summary>
    /// The entity prototype to spawn when dispensing a sampler.
    /// </summary>
    [DataField, AutoNetworkedField] public EntProtoId SamplerPrototype;

    /// <summary>
    /// Minimum time between dispensing samplers or printing genomes.
    /// </summary>
    [DataField, AutoNetworkedField] public TimeSpan DispenseCooldown = TimeSpan.FromSeconds(1);

    /// <summary>
    /// When the console can next dispense a sampler or print a genome.
    /// </summary>
    [ViewVariables, AutoNetworkedField, AutoPausedField] public TimeSpan NextDispense;

    /// <summary>
    /// Popup for dispensing sampler.
    /// </summary>
    [DataField, AutoNetworkedField] public string? SamplerDispensePopup;

    /// <summary>
    /// Popup for printing a genome into a sampler.
    /// </summary>
    [DataField, AutoNetworkedField] public string? GenomePrintPopup;

    /// <summary>
    /// Popup for accepting sampler with gene data.
    /// </summary>
    [DataField, AutoNetworkedField] public string? SamplerInsertPopup;

    /// <summary>
    /// Status message displayed at the bottom of the console window.
    /// </summary>
    [ViewVariables, AutoNetworkedField] public string? ConsoleStatus;
}
