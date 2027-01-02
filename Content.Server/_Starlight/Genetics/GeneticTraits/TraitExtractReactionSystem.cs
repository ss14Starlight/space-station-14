using System.Linq;
using Content.Shared._Starlight.Genetics.GeneticTraits;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;
using Content.Shared._Starlight.Xenobiology.Genetics;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.Genetics.GeneticTraits;

/// <summary>
/// Handles all traits that make slime extracts react to reagents. See <see cref="TraitExtractReactionPart"/>.
/// </summary>
public sealed partial class TraitExtractReactionSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Reactions happen here instead of when the solution changes, since the extract must not be deleted while
        // something is still busy filling it. Paused entities are skipped by the enumerator.
        var query = EntityQueryEnumerator<TraitExtractReactionComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Pending.Count == 0) continue;

            // One reagent may set off several traits. They all happen, even though the first one uses up the extract.
            foreach (var (part, time) in comp.Pending.ToList())
            {
                if (_timing.CurTime < time) continue;
                comp.Pending.Remove(part);
                comp.Spent = true;
                React((uid, comp), part);
            }

            if (comp.Spent && comp.Pending.Count == 0)
                QueueDel(uid);
        }
    }

    private void React(Entity<TraitExtractReactionComponent> ent, TraitExtractReactionPart part)
    {
        var scale = ent.Comp.Reactions[part];
        if (part.ScaleWithReagent)
        {
            var amount = GetSolution(ent)?.GetTotalPrototypeQuantity(part.Reagent) ?? FixedPoint2.Zero;
            scale *= FixedPoint2.Min(amount, part.Maximum).Float();
        }

        _effects.ApplyEffects(ent, part.Effects, scale);
    }

    private Solution? GetSolution(EntityUid uid) =>
        TryComp<GeneticExtractComponent>(uid, out var extract)
        && _solutions.TryGetSolution(uid, extract.Solution, out _, out var solution)
            ? solution
            : null;

    /// <summary>
    /// Sets off the reactions that the extract has enough reagents for, and stops those it no longer does.
    /// </summary>
    private void UpdatePending(Entity<TraitExtractReactionComponent> ent)
    {
        if (ent.Comp.Spent || GetSolution(ent) is not { } solution) return;

        foreach (var part in ent.Comp.Reactions.Keys)
        {
            if (solution.GetTotalPrototypeQuantity(part.Reagent) >= part.Minimum)
                ent.Comp.Pending.TryAdd(part, _timing.CurTime + part.Delay);
            else
                ent.Comp.Pending.Remove(part);
        }
    }

    [SubscribeLocalEvent]
    private void OnSolutionChanged(Entity<TraitExtractReactionComponent> ent, ref SolutionChangedEvent args) => UpdatePending(ent);

    [SubscribeLocalEvent]
    private void OnUpdateTraitComponents(Entity<TraitExtractReactionComponent> ent, ref UpdateTraitComponentsEvent args)
    {
        // Already used up, so let the remaining reactions finish as they are.
        if (ent.Comp.Spent) return;

        // The event carries the full set of traits, so rebuild from scratch rather than adding to the previous state.
        ent.Comp.Reactions.Clear();

        foreach (var (id, strength) in args.Traits.Traits)
        {
            if (!_prototype.TryIndex(id, out var trait)) continue;
            foreach (var part in trait.Parts)
            {
                if (part is TraitExtractReactionPart reaction)
                    ent.Comp.Reactions[reaction] = strength.Float();
            }
        }

        foreach (var part in ent.Comp.Pending.Keys.Where(part => !ent.Comp.Reactions.ContainsKey(part)).ToList())
            ent.Comp.Pending.Remove(part);

        if (ent.Comp.Reactions.Count == 0)
            RemComp(ent, ent.Comp);
        else
            UpdatePending(ent); // the extract may have been filled before it got the trait
    }
}
