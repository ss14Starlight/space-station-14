using System.Linq;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Mood;
using Content.Shared._Starlight.Nutrition.Events;
using Content.Shared._Starlight.Weapons.Melee.Events;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Coordinates;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using GenesComponent = Content.Shared._Starlight.Genetics.Genes.Components.GenesComponent;
// ReSharper disable UseCollectionExpression

namespace Content.Shared._Starlight.Xenobiology.Genetics;

public sealed partial class GeneticSlimeSystem : EntitySystem
{
    [Dependency] private GenesSystem _genesSystem = null!;
    [Dependency] private IndividualGeneSystem _individualGeneSystem = null!;
    [Dependency] private HungerSystem _hungerSystem = null!;
    [Dependency] private IPrototypeManager _prototypeManager = null!;
    [Dependency] private IRobustRandom _robustRandom = null!;
    [Dependency] private MobStateSystem _mobState = null!;
    [Dependency] private MoodSystem _mood = null!;
    [Dependency] private SharedAudioSystem _audio = null!;
    [Dependency] private SharedContainerSystem _container = null!;

    /// <summary>
    /// True while <see cref="Split"/> is spawning children. A child's MapInit runs inside the spawn call, before
    /// <see cref="GeneticSlimeComponent.ShouldAddStarters"/> can be set on it, so this stops it adding starter genes.
    /// </summary>
    private bool _splitting;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GeneticSlimeComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<GeneticSlimeComponent, AfterMeleeHitEvent>(OnAfterMeleeHit);
    }

    private void OnMapInit(Entity<GeneticSlimeComponent> entity, ref MapInitEvent args)
    {
        if (_splitting || !entity.Comp.ShouldAddStarters) return;
        if (!TryComp<GenesComponent>(entity.Owner, out var genesComponent)) return;
        foreach (var id in entity.Comp.StartingGeneIDs)
        {
            var gene = _individualGeneSystem.GeneFromSample(id);
            if (gene is null) continue;
            _genesSystem.InsertGene((entity, genesComponent), gene.Value);
        }
        _genesSystem.UpdateTraits((entity, genesComponent));
    }

    private void OnAfterMeleeHit(Entity<GeneticSlimeComponent> entity, ref AfterMeleeHitEvent args)
    {
        // Only mobs are food. Slimes attack structures because they are agitated, not to feed.
        foreach (var target in args.HitEntities)
        {
            if (HasComp<MobStateComponent>(target))
                _hungerSystem.ModifyHunger(entity.Owner, entity.Comp.BiteNutritionGain);
        }

        // Must happen before splitting, so that the children are affected by the last bite.
        if (args.DealedDamage.AnyPositive())
        {
            foreach (var target in args.HitEntities)
            {
                if (!HasComp<MobStateComponent>(target) || _mobState.IsDead(target)) continue;
                var ev = new AteMobEvent(target);
                RaiseLocalEvent(entity, ref ev);
            }
        }

        TrySplit(entity);
    }

    /// <summary>
    /// Whether a slime could eat this, if it had <see cref="TraitOmnivoreComponent"/>.
    /// </summary>
    public bool IsEdibleProduce(EntityUid uid) =>
        HasComp<ProduceComponent>(uid)
        && !HasComp<MobStateComponent>(uid) // Killer tomatoes are both. Those have to be bitten.
        && !TerminatingOrDeleted(uid)
        && !EntityManager.IsQueuedForDeletion(uid)
        && !_container.IsEntityInContainer(uid);

    /// <summary>
    /// Makes an omnivorous slime eat a whole piece of produce, splitting it if that makes it full.
    /// </summary>
    public bool TryEatProduce(Entity<GeneticSlimeComponent> entity, EntityUid produce)
    {
        if (!HasComp<TraitOmnivoreComponent>(entity) || !IsEdibleProduce(produce)) return false;

        if (TryComp<MeleeWeaponComponent>(entity, out var melee))
            _audio.PlayPredicted(melee.HitSound, Transform(entity).Coordinates, entity);
        PredictedQueueDel(produce);
        _hungerSystem.ModifyHunger(entity.Owner, entity.Comp.BiteNutritionGain);
        TrySplit(entity);
        return true;
    }

    private void TrySplit(Entity<GeneticSlimeComponent> entity)
    {
        if (!TryComp<HungerComponent>(entity.Owner, out var hungerComponent)) return;
        if (_hungerSystem.GetHungerThreshold(hungerComponent) > HungerThreshold.Okay)
        {
            Split(entity);
        }
    }

    private void Split(Entity<GeneticSlimeComponent> entity)
    {
        if (!TryComp<HungerComponent>(entity.Owner, out var hungerComponent)) return;
        if (!TryComp<GenesComponent>(entity.Owner, out var genesComponent)) return;
        var newNutrition = _hungerSystem.GetHunger(hungerComponent) / entity.Comp.SplitAmount;
        for (var i = 0; i < entity.Comp.SplitAmount; i++)
        {
            var protoName = entity.Comp.SplitEntity;
            EntityUid split;
            _splitting = true;
            try
            {
                split = PredictedSpawnAtPosition(protoName, entity.Owner.ToCoordinates());
            }
            finally
            {
                _splitting = false;
            }
            _hungerSystem.SetHunger(split, newNutrition);
            _mood.CopyMood(entity.Owner, split);
            var newGeneticSlimeComponent = EnsureComp<GeneticSlimeComponent>(split);
            newGeneticSlimeComponent.ShouldAddStarters = false; // Just in case an attempt to add the starter genes happens after Split
            var newGenesComponent = EnsureComp<GenesComponent>(split);

            // Children share the parent's gene entities; only the references are copied.
            foreach (var gene in genesComponent.Genes)
                _genesSystem.InsertGene((split, newGenesComponent), gene);

            if (_robustRandom.NextDouble() < 0.25d)
            {
                var shouldAdd = false;
                var shouldRemove = false;
                var chance = _robustRandom.NextDouble();
                switch (chance)
                {
                    case < 3.0/5.0:
                        shouldAdd = true; // Add a gene
                        break;
                    case < 4.0/5.0:
                        shouldRemove = true; // Remove a gene
                        break;
                    default:
                        shouldAdd = true; // Swap a gene
                        shouldRemove = true;
                        break;
                }

                if (newGenesComponent.Genes.Count == 0)
                    shouldRemove = false;
                if (shouldRemove)
                {
                    var indexToRemove = _robustRandom.Next(newGenesComponent.Genes.Count);
                    var geneToRemove = newGenesComponent.Genes.ElementAt(indexToRemove);
                    _genesSystem.RemoveGene((split, newGenesComponent), geneToRemove);
                }
                if (shouldAdd)
                {
                    var newGene = _individualGeneSystem.GenerateGeneFromEntity((split, newGenesComponent));
                    _genesSystem.InsertGene((split, newGenesComponent), newGene);
                }
            }
            _genesSystem.UpdateTraits((split, newGenesComponent));
        }
        PredictedQueueDel(entity.Owner);
    }
}
