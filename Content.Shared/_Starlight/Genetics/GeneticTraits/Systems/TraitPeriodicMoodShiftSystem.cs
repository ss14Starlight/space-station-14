using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;
using Content.Shared._Starlight.Mood;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Systems;

public sealed partial class TraitPeriodicMoodShiftSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MoodSystem _mood = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Paused entities are skipped by the enumerator.
        var query = EntityQueryEnumerator<TraitPeriodicMoodShiftComponent, MoodComponent>();
        while (query.MoveNext(out var uid, out var shifter, out var mood))
        {
            if (_mobState.IsIncapacitated(uid)) continue;

            foreach (var (cooldown, nextShift) in shifter.WhenNextShifts)
            {
                if (_timing.CurTime < nextShift) continue;

                _mood.ShiftMood((uid, mood), shifter.Shifts[cooldown]);

                // Timers fall behind while the entity is incapacitated. Drop the missed shifts instead of catching up.
                var next = nextShift + cooldown;
                if (next <= _timing.CurTime)
                    next = _timing.CurTime + cooldown;
                shifter.WhenNextShifts[cooldown] = next;
                Dirty(uid, shifter);
            }
        }
    }

    [SubscribeLocalEvent]
    private void OnUpdateTraitComponents(Entity<TraitPeriodicMoodShiftComponent> ent, ref UpdateTraitComponentsEvent args)
    {
        // The event carries the full set of traits, so rebuild from scratch rather than adding to the previous state.
        ent.Comp.Shifts.Clear();
        ent.Comp.WhenNextShifts.Clear();

        foreach (var (id, strength) in args.Traits.Traits)
        {
            if (!_prototype.TryIndex(id, out var trait)) continue;
            foreach (var part in trait.Parts)
            {
                if (part is not TraitPeriodicMoodShiftPart shift) continue;
                ent.Comp.Shifts[shift.Cooldown] =
                    ent.Comp.Shifts.GetValueOrDefault(shift.Cooldown) + (shift.Amount * strength.Float());
                ent.Comp.WhenNextShifts[shift.Cooldown] = _timing.CurTime + shift.Cooldown;
            }
        }

        if (ent.Comp.Shifts.Count == 0)
            RemComp(ent, ent.Comp);
        else
            Dirty(ent);
    }
}
