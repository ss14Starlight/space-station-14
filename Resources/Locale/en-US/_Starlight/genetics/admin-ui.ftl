# Command
cmd-geneticsadmin-desc = Opens the genetics admin tools.
cmd-geneticsadmin-help = Usage: geneticsadmin [entity]
    Opens on the genome of the entity if one is given.
cmd-geneticsadmin-hint-entity = [entity]
cmd-geneticsadmin-invalid-entity = "{ $entity }" is not an entity with a genome.

# Verb
genetics-admin-verb = Edit genome
genetics-admin-verb-description = Open the genetics admin tools on this entity's genome.

# Window
genetics-admin-title = Genetics Admin
genetics-admin-tab-genes = Genes
genetics-admin-tab-genomes = Genomes
genetics-admin-refresh = Refresh
genetics-admin-refresh-tooltip = Fetches the current genes and genomes. Unsaved changes are kept.
genetics-admin-search = Search...
genetics-admin-revert = Revert
genetics-admin-add = Add
genetics-admin-remove = Remove

genetics-admin-gene-named = { $name } ({ $technicalName }) [{ $entity }]
genetics-admin-gene-unnamed = { $technicalName } [{ $entity }]
genetics-admin-gene-uses = { $gene } - { $uses ->
    [0] unused
    [one] 1 use
   *[other] { $uses } uses
}
genetics-admin-holder = { $name } [{ $entity }]

# Gene editor
genetics-admin-no-gene = No gene selected
genetics-admin-new-gene = New gene
genetics-admin-new = New
genetics-admin-duplicate = Duplicate
genetics-admin-duplicate-tooltip = Starts a new gene with the name and traits of the selected one.
genetics-admin-technical-name = Technical name:
genetics-admin-name = Name:
genetics-admin-sequence = Sequence:
genetics-admin-random-placeholder = Random
genetics-admin-name-placeholder = None
genetics-admin-pinned = Keep when unused
genetics-admin-pinned-tooltip = Applies immediately. Genes without this are deleted shortly after nothing uses them anymore.
genetics-admin-traits = Traits and strengths:
genetics-admin-trait-threshold = needs { $threshold }
genetics-admin-add-trait = Add trait
genetics-admin-unsaved = Unsaved changes
genetics-admin-save = Save to all uses
genetics-admin-create = Create

# Uses
genetics-admin-uses-none-selected = Uses
genetics-admin-uses = Uses ({ $count })
genetics-admin-use = { $kind }: { $holder }
genetics-admin-kind-genome = Genome
genetics-admin-kind-sampler = Sampler
genetics-admin-kind-console = Console
genetics-admin-edit-genome = Edit genome
genetics-admin-teleport = Teleport
genetics-admin-view-variables = VV

# Genome editor
genetics-admin-no-genome = No entity selected
genetics-admin-genome-genes = Genome ({ $count })
genetics-admin-available-genes = Other genes
genetics-admin-edit-gene = Edit
genetics-admin-resulting-traits = Resulting traits:
genetics-admin-trait-total = { $trait }: { $strength } / { $threshold } ({ $status })
genetics-admin-trait-active = active
genetics-admin-trait-too-weak = below threshold
genetics-admin-trait-wrong-class = no effect on this entity
genetics-admin-genome-unsaved = Changes not applied yet
genetics-admin-set-genome = Set genome
genetics-admin-set-genome-tooltip = Replaces the entity's genome with the one shown here.

# Results
genetics-admin-result-created = Created { $gene }.
genetics-admin-result-modified = Changed { $gene } everywhere it is used.
genetics-admin-result-pinned = { $gene } will be kept when unused.
genetics-admin-result-unpinned = { $gene } will be deleted when unused.
genetics-admin-result-genome-set = Set the genome of { $target } to { $count ->
    [one] 1 gene
   *[other] { $count } genes
}.
genetics-admin-result-gene-gone = That gene no longer exists.
genetics-admin-result-genome-gone = That entity no longer exists or has no genome.
genetics-admin-result-genome-gene-gone = Not set: a gene in the genome no longer exists. It has been removed from the list.
genetics-admin-result-name-too-long = Names can be at most { $max } characters long.
genetics-admin-result-bad-technical-name = Technical names must be 1 to { $max } letters and digits.
genetics-admin-result-technical-name-taken = The technical name { $name } is already taken.
genetics-admin-result-bad-sequence = Sequences must be 1 to { $max } of the letters A, C, T and G.
genetics-admin-result-unknown-trait = There is no trait { $trait }.
genetics-admin-result-bad-strength = Trait strengths must be between -{ $max } and { $max }.
