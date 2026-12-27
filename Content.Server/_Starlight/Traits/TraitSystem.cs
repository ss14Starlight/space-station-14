using System.Linq;
using Content.Shared._FarHorizons.Traits;
using Content.Shared._Starlight.Traits;
using Content.Shared._Starlight.Traits.Effects;
using Content.Shared.GameTicking;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Content.Shared._Starlight.CCVar;
using Content.Shared.Whitelist;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Robust.Shared.Containers;

namespace Content.Server._Starlight.Traits;

/// <summary>
/// Server system that validates and applies traits to players on spawn.
/// </summary>
public sealed partial class TraitSystem : EntitySystem
{
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private ILogManager _log = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSystem = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private SharedContainerSystem _containers = default!;

    private int _maxTraitCount;
    private int _maxTraitPoints;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete, before: [typeof(Content.Server.Antag.AntagSelectionSystem)]);

        Subs.CVar(_config, StarlightCCVars.MaxTraitCount, value => _maxTraitCount = value, true);
        Subs.CVar(_config, StarlightCCVars.MaxTraitPoints, value => _maxTraitPoints = value, true);
    }

    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        // Check if player's job allows traits
        if (args.JobId == null ||
            !_prototype.TryIndex<JobPrototype>(args.JobId, out var jobProto) ||
            !jobProto.ApplyTraits)
            return;

        ApplyTraits(args.Mob, args.Profile, args.Player);
    }

    /// <summary>
    /// Applies traits to an entity.
    /// </summary>
    public void ApplyTraits(EntityUid Mob, HumanoidCharacterProfile profile, ICommonSession session)
    {
        var validTraits = ValidateTraits(Mob, profile.TraitPreferences, session, profile);
        var orderedTraits = validTraits.OrderBy(traitId => _prototype.TryIndex(traitId, out var trait) ? trait.Priority : int.MaxValue).ThenBy(traitId => traitId.Id, StringComparer.Ordinal);

        foreach (var traitId in orderedTraits)
        {
            if (!_prototype.TryIndex(traitId, out var trait))
                continue;

            ApplyTrait(Mob, trait);
        }

        var ev = new TraitsApplied();
        RaiseLocalEvent(Mob, ref ev);
    }

    /// <summary>
    /// Validates a set of trait selections against all rules and returns the valid subset.
    /// </summary>
    private HashSet<ProtoId<TraitPrototype>> ValidateTraits(
        EntityUid player,
        IReadOnlySet<ProtoId<TraitPrototype>> selectedTraits,
        ICommonSession? session,
        HumanoidCharacterProfile? profile)
    {
        var validTraits = new HashSet<ProtoId<TraitPrototype>>();
        var totalPoints = 0;
        var traitCount = 0;
        var categoryTraitCounts = new Dictionary<ProtoId<TraitCategoryPrototype>, int>();
        var categoryPointTotals = new Dictionary<ProtoId<TraitCategoryPrototype>, int>();

        foreach (var traitId in TraitOrdering.OrderForValidation(selectedTraits, _prototype))
        {
            if (!_prototype.TryIndex(traitId, out var trait))
            {
                Log.Warning($"Unknown trait ID in player preferences: {traitId}");
                continue;
            }

            // Check global trait count limit
            if (traitCount >= _maxTraitCount)
            {
                Log.Warning($"Trait {traitId} rejected: global trait count limit ({_maxTraitCount}) exceeded");
                continue;
            }

            // Check global points limit
            if (totalPoints + trait.Cost > _maxTraitPoints)
            {
                Log.Warning(
                    $"Trait {traitId} rejected: global points limit ({_maxTraitPoints}) would be exceeded");
                continue;
            }

            // Check category limits
            if (!ValidateCategoryLimits(trait, categoryTraitCounts, categoryPointTotals))
            {
                Log.Warning($"Trait {traitId} rejected: category limits exceeded");
                continue;
            }

            // Check conflicts with already selected traits
            var hasConflict = false;
            foreach (var validTraitId in validTraits)
            {
                // Check if current trait conflicts with valid trait
                if (trait.Conflicts.Contains(validTraitId))
                {
                    Log.Warning($"Trait {traitId} rejected: conflicts with {validTraitId}");
                    hasConflict = true;
                    break;
                }

                // Check if valid trait conflicts with current trait
                if (_prototype.TryIndex(validTraitId, out var validTrait) &&
                    validTrait.Conflicts.Contains(traitId))
                {
                    Log.Warning($"Trait {traitId} rejected: {validTraitId} conflicts with it");
                    hasConflict = true;
                    break;
                }
            }

            if (hasConflict)
                continue;

            // Check requirements
            if (!JobRequirements.TryRequirementsMet(trait.Requirements, session, null, out _, EntityManager, _prototype, profile))
            {
                Log.Warning($"Trait {traitId} rejected: requirements not met");
                continue;
            }

            // Trait is valid, add it
            validTraits.Add(traitId);
            totalPoints += trait.Cost;
            traitCount++;

            // Update category tracking
            categoryTraitCounts.TryGetValue(trait.Category, out var catCount);
            categoryTraitCounts[trait.Category] = catCount + 1;

            categoryPointTotals.TryGetValue(trait.Category, out var catPoints);
            categoryPointTotals[trait.Category] = catPoints + trait.Cost;
        }

        return new HashSet<ProtoId<TraitPrototype>>(selectedTraits.Where(validTraits.Contains));
    }

    /// <summary>
    /// Validates that adding a trait wouldn't exceed category-specific limits.
    /// </summary>
    private bool ValidateCategoryLimits(
        TraitPrototype trait,
        Dictionary<ProtoId<TraitCategoryPrototype>, int> categoryTraitCounts,
        Dictionary<ProtoId<TraitCategoryPrototype>, int> categoryPointTotals)
    {
        if (!_prototype.TryIndex(trait.Category, out var category))
            return true; // Unknown category, allow it

        categoryTraitCounts.TryGetValue(trait.Category, out var currentCount);
        categoryPointTotals.TryGetValue(trait.Category, out var currentPoints);

        // Check category trait count limit
        if (category.MaxTraits.HasValue && currentCount >= category.MaxTraits.Value)
            return false;

        // Check category points limit
        if (category.MaxPoints.HasValue && currentPoints + trait.Cost > category.MaxPoints.Value)
            return false;

        return true;
    }

    /// <summary>
    /// Applies a trait's effects to an entity.
    /// </summary>
    private void ApplyTrait(EntityUid player, TraitPrototype trait)
    {
        if (_whitelistSystem.IsWhitelistFail(trait.Whitelist, player) ||
            _whitelistSystem.IsWhitelistPass(trait.Blacklist, player))
            return;

        var transform = Transform(player);

        var effectCtx = new TraitEffectContext
        {
            Player = player,
            EntMan = EntityManager,
            Proto = _prototype,
            CompFactory = _factory,
            LogMan = _log,
            Transform = transform,
        };

        foreach (var effect in trait.Effects)
        {
            try
            {
                // Handle SpawnItemInHandEffect specially since it needs server-side systems
                if (effect is SpawnItemInHandEffect spawnEffect)
                    ApplySpawnItemEffect(player, spawnEffect, transform);
                // Handle SpawnItemAsImplantEffect specially since it needs server-side systems
                else if (effect is SpawnItemAsImplantEffect spawnImplantEffect)
                    ApplySpawnImplantEffect(player, spawnImplantEffect, transform);
                else
                    effect.Apply(effectCtx);
            }
            catch (Exception e)
            {
                Log.Error($"Error applying effect {effect.GetType().Name} for trait {trait.ID}: {e}");
            }
        }
    }

    /// <summary>
    /// Handles the SpawnItemInHandEffect since it requires server-side systems.
    /// </summary>
    private void ApplySpawnItemEffect(EntityUid player, SpawnItemInHandEffect effect, TransformComponent transform)
    {
        if (!TryComp<HandsComponent>(player, out var hands))
        {
            Log.Warning("Cannot spawn trait item: player has no hands component");
            return;
        }

        var coords = transform.Coordinates;
        var item = Spawn(effect.Item, coords);

        if (!_hands.TryPickup(player, item, checkActionBlocker: false, handsComp: hands))
            Log.Debug($"Could not pick up trait item {effect.Item}, leaving at feet");
    }

    /// <summary>
    /// Handles the SpawnItemAsImplantEffect since it requires server-side systems.
    /// </summary>
    private void ApplySpawnImplantEffect(EntityUid player, SpawnItemAsImplantEffect effect, TransformComponent transform)
    {
        if (!TryComp<BodyComponent>(player, out var body))
        {
            Log.Warning("Cannot spawn trait item: player has no body component");
            return;
        }

        var coords = transform.Coordinates;
        var item = SpawnAttachedTo(effect.Item, coords);

        foreach(var part in _body.GetBodyChildren(player))
        {
            if(_body.CanInsertOrgan(part.Id, effect.Slot) && _body.InsertOrgan(part.Id, item, effect.Slot))
                return;
        }
    }

    /// <summary>
    /// Handles ReplaceOrganEffect since it also requires server-side systems.
    /// </summary>
    private void ApplyReplaceOrganEffect(EntityUid player, ReplaceOrganEffect effect, TransformComponent transform){
        if (!TryComp<BodyComponent>(player, out var body))
        {
            Log.Warning("Cannot spawn trait organ: player has no body component");
            return;
        }

        var coords = transform.Coordinates;
        var organ = SpawnAttachedTo(effect.NewOrgan, coords);

        var containerId = SharedBodySystem.GetOrganContainerId(effect.Slot);


        foreach(var part in _body.GetBodyChildren(player))
        {
            if ((!_containers.TryGetContainer(part.Id, containerId, out var container)) || (!_body.CanInsertOrgan(part.Id, effect.Slot))){
                continue;
            }
            if(container.ContainedEntities.Count > 0){
                if(_body.RemoveOrgan(container.ContainedEntities[0]) && _body.InsertOrgan(part.Id, organ, effect.Slot)){
                    return;
                }
            }else{
                continue; // Not really necessary but being explicit with this helped my brain not break.
            }
        }
    }
}
