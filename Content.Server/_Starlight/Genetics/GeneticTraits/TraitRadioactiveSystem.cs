using System.Linq;
using Content.Server.Radiation.Systems;
using Content.Shared._Starlight.Genetics.GeneticTraits;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;
using Content.Shared.EntityConditions;
using Content.Shared.Mobs.Systems;
using Content.Shared.Radiation.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.Genetics.GeneticTraits;

/// <summary>
/// Handles all traits that emit radiation. See <see cref="TraitRadioactivePart"/>.
/// </summary>
public sealed partial class TraitRadioactiveSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private RadiationSystem _radiation = default!;
    [Dependency] private SharedEntityConditionsSystem _conditions = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Conditions such as mood change without any event, so they are checked regularly.
        // Paused entities are skipped by the enumerator.
        var query = EntityQueryEnumerator<TraitRadioactiveComponent, RadiationSourceComponent>();
        while (query.MoveNext(out var uid, out var comp, out var source))
        {
            if (_timing.CurTime < comp.NextUpdate) continue;
            comp.NextUpdate = _timing.CurTime + comp.UpdateInterval;

            var intensity = 0f;
            if (!_mobState.IsIncapacitated(uid))
            {
                foreach (var (part, strength) in comp.Sources)
                {
                    if (_conditions.TryConditions(uid, part.Conditions))
                        intensity += part.Intensity * strength;
                }
            }

            if (!MathHelper.CloseTo(source.Intensity, intensity))
                _radiation.SetIntensity((uid, source), intensity);
        }
    }

    [SubscribeLocalEvent]
    private void OnUpdateTraitComponents(Entity<TraitRadioactiveComponent> ent, ref UpdateTraitComponentsEvent args)
    {
        // The event carries the full set of traits, so rebuild from scratch rather than adding to the previous state.
        ent.Comp.Sources.Clear();

        foreach (var (id, strength) in args.Traits.Traits)
        {
            if (!_prototype.TryIndex(id, out var trait)) continue;
            foreach (var part in trait.Parts.OfType<TraitRadioactivePart>())
                ent.Comp.Sources.Add((part, strength.Float()));
        }

        if (ent.Comp.Sources.Count == 0)
        {
            RemComp<RadiationSourceComponent>(ent);
            RemComp(ent, ent.Comp);
            return;
        }

        // A new source starts out radioactive, which has to wait for the conditions.
        if (!HasComp<RadiationSourceComponent>(ent))
        {
            AddComp<RadiationSourceComponent>(ent);
            _radiation.SetIntensity(ent.Owner, 0f);
        }

        ent.Comp.NextUpdate = _timing.CurTime;
    }
}
