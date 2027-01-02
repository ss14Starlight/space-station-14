using Content.Shared._Starlight.Genetics.GeneticTraits.Components;
using Content.Shared._Starlight.Genetics.GeneticTraits.Parts;
using Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;
using Content.Shared.EntityConditions;
using Content.Shared.Mobs.Systems;
using Content.Shared.Random.Helpers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared._Starlight.Genetics.GeneticTraits.Systems;

public sealed partial class TraitPeriodicItemSpawnerSystem : EntitySystem
{
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private MetaDataSystem _metaDataSystem = default!;
    [Dependency] private EntityManager _entityManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private MobStateSystem _mobStateSystem = default!;
    [Dependency] private SharedEntityConditionsSystem _conditions = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TraitPeriodicItemSpawnerComponent, UpdateTraitComponentsEvent>(OnUpdateTraitComponents);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var query = EntityQueryEnumerator<TraitPeriodicItemSpawnerComponent>();
        while (query.MoveNext(out var uid, out var traitPeriodicItemSpawnerComponent))
        {
            if (_metaDataSystem.EntityPaused(uid)) continue;
            if (_mobStateSystem.IsIncapacitated(uid)) continue;

            // Shared by all collections due this tick, so that they roll independently of each other.
            IRobustRandom? random = null;
            foreach (var kv in traitPeriodicItemSpawnerComponent.WhenNextSpawns)
            {
                var protoid = kv.Key;
                var nextSpawn = kv.Value;
                if (_gameTiming.CurTime < nextSpawn) continue;
                var collection = traitPeriodicItemSpawnerComponent.SpawnCollectionInstances[protoid];

                if (_prototypeManager.TryIndex(protoid, out var proto) && _conditions.TryConditions(uid, proto.Conditions))
                {
                    random ??= SharedRandomExtensions.PredictedRandom(_gameTiming, GetNetEntity(uid));
                    if (PickGroup(collection.Groups, random) is { } group)
                        foreach (var item in group.Items)
                            for (var i = 0; i < item.Amount * collection.Multiplier; i++)
                                _entityManager.PredictedSpawnNextToOrDrop(item.Id, uid);
                }

                // Timers fall behind while the entity is incapacitated. Drop the missed spawns instead of catching up.
                var next = nextSpawn + collection.Cooldown;
                if (next <= _gameTiming.CurTime)
                    next = _gameTiming.CurTime + collection.Cooldown;
                traitPeriodicItemSpawnerComponent.WhenNextSpawns[protoid] = next;
                Dirty(uid, traitPeriodicItemSpawnerComponent);
            }
        }
    }

    /// <summary>
    /// Picks a random group, with each group's chance proportional to its weight.
    /// </summary>
    /// <returns>The picked group, or null if no group has a positive weight.</returns>
    private static SCPGroup? PickGroup(List<SCPGroup> groups, IRobustRandom random)
    {
        var total = 0f;
        foreach (var group in groups)
            total += Math.Max(group.Weight, 0f);

        var roll = random.NextFloat() * total;
        SCPGroup? picked = null;
        foreach (var group in groups)
        {
            if (group.Weight <= 0f) continue;
            picked = group;
            roll -= group.Weight;
            if (roll < 0f) break;
        }

        return picked;
    }

    private void OnUpdateTraitComponents(Entity<TraitPeriodicItemSpawnerComponent> ent, ref UpdateTraitComponentsEvent args)
    {
        var found = false;

        // The event carries the full set of traits, so rebuild from scratch rather than adding to the previous state.
        ent.Comp.SpawnCollectionInstances.Clear();
        ent.Comp.WhenNextSpawns.Clear();

        foreach (var kv in args.Traits.Traits)
        {
            if (!_prototypeManager.TryIndex<GeneticTraitPrototype>(kv.Key,
                    out var traitPeriodicItemSpawnerPrototype)) continue;
            foreach (var part in traitPeriodicItemSpawnerPrototype.Parts)
            {
                if (part is not TraitPeriodicItemSpawnerPart) continue;
                var traitPeriodicItemSpawnerPart = (TraitPeriodicItemSpawnerPart)part;
                found = true;
                _entityManager.EnsureComponent<TraitPeriodicItemSpawnerComponent>(ent.Owner, out var traitPeriodicItemSpawnerComponent);
                foreach (var collection in traitPeriodicItemSpawnerPart.Collections)
                {
                    if (!_prototypeManager.TryIndex<SpawnCollectionPrototype>(collection, out var collectionProto))
                        continue;
                    var instance = new SpawnCollectionInstance(collectionProto, (int)Math.Floor(kv.Value.Float()));
                    if (traitPeriodicItemSpawnerComponent.SpawnCollectionInstances.TryGetValue(collection, out var collectionInstance))
                        instance += collectionInstance;
                    traitPeriodicItemSpawnerComponent.SpawnCollectionInstances[collection] = instance;
                    traitPeriodicItemSpawnerComponent.WhenNextSpawns[collection] = _gameTiming.CurTime + instance.Cooldown;
                }
            }
        }

        if (!found)
            _entityManager.RemoveComponent<TraitPeriodicItemSpawnerComponent>(ent.Owner);
    }
}
