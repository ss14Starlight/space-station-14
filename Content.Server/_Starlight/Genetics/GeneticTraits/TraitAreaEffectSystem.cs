using System.Linq;
using Content.Shared._Starlight.Genetics.GeneticTraits;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;
using Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;
using Content.Shared.EntityEffects;
using Content.Shared.Mobs.Systems;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.Genetics.GeneticTraits;

/// <summary>
/// Handles all traits that periodically affect their surroundings. See <see cref="TraitAreaEffectPart"/>.
/// </summary>
public sealed partial class TraitAreaEffectSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;

    private readonly List<(EntityUid Uid, TraitAreaEffectPart Part, float Strength, float Radius)> _due = [];
    private readonly HashSet<EntityUid> _nearby = [];

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // The effects can do anything, so finish enumerating first. Paused entities are skipped by the enumerator.
        _due.Clear();
        var query = EntityQueryEnumerator<TraitAreaEffectComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (_mobState.IsIncapacitated(uid)) continue;

            foreach (var (part, (strength, radius)) in comp.Effects)
            {
                if (_timing.CurTime < comp.WhenNext[part]) continue;

                // Timers fall behind while the entity is incapacitated. Drop the missed effects instead of catching up.
                comp.WhenNext[part] += part.Cooldown;
                if (comp.WhenNext[part] <= _timing.CurTime)
                    comp.WhenNext[part] = _timing.CurTime + part.Cooldown;

                _due.Add((uid, part, strength, radius));
            }
        }

        foreach (var (uid, part, strength, radius) in _due)
        {
            if (!TerminatingOrDeleted(uid))
                Apply(uid, part, strength, radius);
        }
    }

    private void Apply(EntityUid uid, TraitAreaEffectPart part, float strength, float radius)
    {
        if (part.Targets == null)
        {
            _effects.ApplyEffects(uid, part.Effects, strength);
            return;
        }

        _nearby.Clear();
        _lookup.GetEntitiesInRange(Transform(uid).Coordinates, radius, _nearby, LookupFlags.Uncontained);
        foreach (var target in _nearby)
        {
            // Something else may have already used it up during this tick.
            if (target == uid || TerminatingOrDeleted(target) || EntityManager.IsQueuedForDeletion(target)) continue;

            if (_whitelist.CheckBoth(target, part.Ignored, part.Targets))
                _effects.ApplyEffects(target, part.Effects, strength);
        }
    }

    [SubscribeLocalEvent]
    private void OnUpdateTraitComponents(Entity<TraitAreaEffectComponent> ent, ref UpdateTraitComponentsEvent args)
    {
        // The event carries the full set of traits, so rebuild from scratch rather than adding to the previous state.
        ent.Comp.Effects.Clear();

        var bonuses = new Dictionary<ProtoId<GeneticTraitPrototype>, float>();
        var multipliers = new Dictionary<ProtoId<GeneticTraitPrototype>, float>();
        foreach (var (id, strength) in args.Traits.Traits)
        {
            if (!_prototype.TryIndex(id, out var trait)) continue;
            foreach (var bonus in trait.Parts.OfType<TraitAreaRadiusPart>())
                bonuses[bonus.Trait] = bonuses.GetValueOrDefault(bonus.Trait) + (bonus.RadiusPerStrength * strength.Float());
            foreach (var bonus in trait.Parts.OfType<TraitAreaStrengthPart>())
                multipliers[bonus.Trait] = multipliers.GetValueOrDefault(bonus.Trait, 1f) * bonus.Multiplier;
        }

        foreach (var (id, strength) in args.Traits.Traits)
        {
            if (!_prototype.TryIndex(id, out var trait)) continue;
            foreach (var part in trait.Parts.OfType<TraitAreaEffectPart>())
            {
                var radius = part.Radius + (part.RadiusPerStrength * strength.Float()) + bonuses.GetValueOrDefault(id);
                ent.Comp.Effects[part] = (strength.Float() * multipliers.GetValueOrDefault(id, 1f), radius);
                ent.Comp.WhenNext.TryAdd(part, _timing.CurTime + part.Cooldown);
            }
        }

        foreach (var part in ent.Comp.WhenNext.Keys.Where(part => !ent.Comp.Effects.ContainsKey(part)).ToList())
            ent.Comp.WhenNext.Remove(part);

        if (ent.Comp.Effects.Count == 0)
            RemComp(ent, ent.Comp);
    }
}
