using Content.Server.Atmos.EntitySystems;
using Content.Server.Radiation.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;
using Content.Shared._Starlight.Mood;
using Content.Shared.Atmos;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.Genetics.GeneticTraits;

/// <summary>
/// Handles all traits that react to the surrounding atmosphere. See <see cref="TraitAtmosReactionPart"/>.
/// </summary>
public sealed partial class TraitAtmosReactionSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MoodSystem _mood = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Paused entities are skipped by the enumerator.
        var query = EntityQueryEnumerator<TraitAtmosReactionComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (_timing.CurTime < comp.NextUpdate) continue;
            comp.NextUpdate = _timing.CurTime + comp.UpdateInterval;

            if (!_mobState.IsDead(uid))
                React((uid, comp));
        }
    }

    private void React(Entity<TraitAtmosReactionComponent> ent)
    {
        var mixture = _atmosphere.GetContainingMixture(ent.Owner);
        var radiation = CompOrNull<RadiationReceiverComponent>(ent)?.CurrentRadiation ?? 0f;
        var seconds = (float) ent.Comp.UpdateInterval.TotalSeconds;
        var mood = 0f;
        var healing = 0f;
        var damage = new DamageSpecifier();

        foreach (var (part, strength) in ent.Comp.Reactions)
        {
            var scale = strength * seconds;
            if (InRange(part, mixture, radiation))
            {
                mood += part.Mood * scale;
                healing += part.Healing * scale;
            }
            else
            {
                mood -= part.Mood * scale;
                damage += part.Damage * scale;
            }
        }

        if (!_mobState.IsIncapacitated(ent))
            _mood.ShiftMood(ent.Owner, mood);

        // Damage goes first, so that healing from one trait can make up for damage from another.
        if (!damage.Empty)
            _damageable.TryChangeDamage(ent.Owner, damage, ignoreResistances: true, interruptsDoAfters: false);
        if (healing > 0f && !_mobState.IsDead(ent))
            _damageable.HealEvenly(ent.Owner, -FixedPoint2.New(healing));
    }

    /// <summary>
    /// Whether the atmosphere satisfies the trait part. No atmosphere at all counts as a vacuum.
    /// </summary>
    private static bool InRange(TraitAtmosReactionPart part, GasMixture? mixture, float radiation)
    {
        var value = part.Radiation ? radiation : (part.Gas is { } gas ? mixture?.GetMoles(gas) : mixture?.Pressure) ?? 0f;
        return value >= part.Min && value < part.Max;
    }

    [SubscribeLocalEvent]
    private void OnUpdateTraitComponents(Entity<TraitAtmosReactionComponent> ent, ref UpdateTraitComponentsEvent args)
    {
        // The event carries the full set of traits, so rebuild from scratch rather than adding to the previous state.
        ent.Comp.Reactions.Clear();

        foreach (var (id, strength) in args.Traits.Traits)
        {
            if (!_prototype.TryIndex(id, out var trait)) continue;
            foreach (var part in trait.Parts)
            {
                if (part is TraitAtmosReactionPart reaction)
                    ent.Comp.Reactions.Add((reaction, strength.Float()));
            }
        }

        if (ent.Comp.Reactions.Count == 0)
            RemComp(ent, ent.Comp);
        else
            ent.Comp.NextUpdate = _timing.CurTime + ent.Comp.UpdateInterval;
    }
}
