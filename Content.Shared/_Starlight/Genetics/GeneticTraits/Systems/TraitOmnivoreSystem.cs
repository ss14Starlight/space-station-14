using System.Linq;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Systems;

/// <summary>
/// Removes <see cref="TraitOmnivoreComponent"/> along with the trait. The eating itself is up to the slime.
/// </summary>
public sealed partial class TraitOmnivoreSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototype = default!;

    [SubscribeLocalEvent]
    private void OnUpdateTraitComponents(Entity<TraitOmnivoreComponent> ent, ref UpdateTraitComponentsEvent args)
    {
        foreach (var id in args.Traits.Traits.Keys)
        {
            if (_prototype.TryIndex(id, out var trait) && trait.Parts.Any(part => part is TraitOmnivorePart))
                return;
        }

        RemComp(ent, ent.Comp);
    }
}
