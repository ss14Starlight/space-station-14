using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;
using Content.Shared._Starlight.Mood;
using Content.Shared._Starlight.Nutrition.Events;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Systems;

public sealed partial class TraitMoodOnEatSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private MoodSystem _mood = default!;

    [SubscribeLocalEvent]
    private void OnAteMob(Entity<TraitMoodOnEatComponent> ent, ref AteMobEvent args) =>
        _mood.ShiftMood(ent.Owner, ent.Comp.Amount);

    [SubscribeLocalEvent]
    private void OnUpdateTraitComponents(Entity<TraitMoodOnEatComponent> ent, ref UpdateTraitComponentsEvent args)
    {
        var found = false;

        // The event carries the full set of traits, so rebuild from scratch rather than adding to the previous state.
        ent.Comp.Amount = 0f;

        foreach (var (id, strength) in args.Traits.Traits)
        {
            if (!_prototype.TryIndex(id, out var trait)) continue;
            foreach (var part in trait.Parts)
            {
                if (part is not TraitMoodOnEatPart onEat) continue;
                found = true;
                ent.Comp.Amount += onEat.Amount * strength.Float();
            }
        }

        if (found)
            Dirty(ent);
        else
            RemComp(ent, ent.Comp);
    }
}
