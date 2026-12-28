using System.Linq;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Damage.Systems;

public sealed partial class DamageableSystem
{
    private static DamageModifierSet? ApplyAdditiveModifiers(DamageableComponent damageable, DamageModifierSet? modifiers)
    {
        if (damageable.AdditiveCoefficients.Count == 0 && damageable.AdditiveModifiers.Count == 0)
            return modifiers;

        // Never write entity-specific changes back into the prototype.
        var result = modifiers == null ? new DamageModifierSet() : new DamageModifierSet(modifiers);
        foreach (var ((_, key), value) in damageable.AdditiveCoefficients)
            result.Coefficients[key] = result.Coefficients.GetValueOrDefault(key, 1f) + value;

        foreach (var ((_, key), value) in damageable.AdditiveModifiers)
            result.FlatReductions[key] = result.FlatReductions.GetValueOrDefault(key) + value;

        return result;
    }

    /// <summary>
    /// Resolves data-only damage instructions into the concrete damage types stored by a damageable component.
    /// Mix-max healing is not meaningful for stored absolute damage, so it is discarded here.
    /// </summary>
    private DamageSpecifier ResolveStoredDamage(EntityUid uid, DamageSpecifier damage)
    {
        if (damage.DamageGroupDict.Count != 0)
            damage = damage.ResolveGroups(_prototypeManager);

        if (damage.MixMax != null)
            damage = new DamageSpecifier(damage) { MixMax = null };

        return FilterExcludedDamageTypes(uid, damage);
    }

    /// <summary>
    /// Checks the damage types allowed by the entity's injury configuration.
    /// </summary>
    public bool SupportsTypeForEntity(InjurableComponent injurable, ProtoId<DamageTypePrototype> type)
        => injurable.ExcludedDamageTypes?.Contains(type) != true && SupportsType(injurable.DamageContainer, type);

    private DamageSpecifier FilterExcludedDamageTypes(EntityUid uid, DamageSpecifier damage)
    {
        if (!_injurableQuery.TryGetComponent(uid, out var injurable)
            || injurable.ExcludedDamageTypes is not { } excludedTypes
            || !excludedTypes.Overlaps(damage.DamageDict.Keys))
            return damage;

        var filtered = new DamageSpecifier(damage);
        foreach (var type in excludedTypes)
            filtered.DamageDict.Remove(type);

        return filtered;
    }

    /// <summary>
    /// Resolves group damage and converts mix-max healing into ordinary per-type healing for this target.
    /// </summary>
    private DamageSpecifier ResolveDamageChange(Entity<DamageableComponent> ent, DamageSpecifier damage)
    {
        if (damage.DamageGroupDict.Count != 0)
            damage = damage.ResolveGroups(_prototypeManager);

        if (damage.MixMax == null)
            return damage;

        var mixMax = damage.MixMax;
        var resolved = new DamageSpecifier(damage)
        {
            MixMax = null,
        };

        if (mixMax.Value >= FixedPoint2.Zero)
            return resolved;

        if (!_injurableQuery.TryGetComponent(ent, out var injurable))
            return resolved;

        var candidateTypes = new HashSet<ProtoId<DamageTypePrototype>>();
        foreach (var groupId in mixMax.Groups)
        {
            if (!_prototypeManager.TryIndex(groupId, out var group))
                continue;

            foreach (var type in group.DamageTypes)
            {
                candidateTypes.Add(type);
            }
        }

        foreach (var type in mixMax.Types)
        {
            candidateTypes.Add(type);
        }

        var candidates = new List<(ProtoId<DamageTypePrototype> Type, FixedPoint2 Damage)>();
        foreach (var type in candidateTypes)
        {
            if (!SupportsTypeForEntity(injurable, type))
                continue;

            var current = ent.Comp.Damage.DamageDict.GetValueOrDefault(type);
            var pending = resolved.DamageDict.GetValueOrDefault(type);
            var available = FixedPoint2.Max(FixedPoint2.Zero, current + pending);
            if (available > FixedPoint2.Zero)
                candidates.Add((type, available));
        }

        var remaining = -mixMax.Value;
        foreach (var (type, available) in candidates
                    .OrderByDescending(candidate => candidate.Damage)
                    .ThenBy(candidate => candidate.Type.Id, StringComparer.Ordinal))
        {
            var healing = FixedPoint2.Min(available, remaining);
            if (!resolved.DamageDict.TryAdd(type, -healing))
                resolved.DamageDict[type] -= healing;

            remaining -= healing;
            if (remaining <= FixedPoint2.Zero)
                break;
        }

        return resolved;
    }

    public void ClearAllDamage(Entity<DamageableComponent?> ent) =>
        SetAllDamage(ent, FixedPoint2.Zero);

    // Begin Stellar - We need to be able to change DamageContainer to make cultists vulnerable to Holy Damage
    public void SetDamageContainerID(Entity<InjurableComponent?> ent, ProtoId<DamageContainerPrototype>? damageContainerId)
    {
        if (!_injurableQuery.Resolve(ent, ref ent.Comp, false))
            return;

        ent.Comp.DamageContainer = damageContainerId;
        Dirty(ent);
    }
    // End Stellar

    /// <summary>
    ///     Adds to the additive damage modifiers of the DamageableComponent
    /// </summary>
    public void AddAdditiveModifierSet(Entity<DamageableComponent?> ent, EntityUid source, DamageModifierSet mods)
    {
        if(!Resolve(ent, ref ent.Comp))
            return;

        foreach (var coefficient in mods.Coefficients)
            ent.Comp.AdditiveCoefficients.TryAdd((source, coefficient.Key), coefficient.Value);

        foreach (var modifier in mods.FlatReductions)
            ent.Comp.AdditiveModifiers.TryAdd((source, modifier.Key), modifier.Value);
    }

    /// <summary>
    ///     Subtracts from the additive damage modifiers of the DamageableComponent
    /// </summary>
    public void RemoveAdditiveModifierSet(Entity<DamageableComponent?> ent, EntityUid source, DamageModifierSet mods)
    {
        if(!Resolve(ent, ref ent.Comp))
            return;

        foreach (var coefficient in mods.Coefficients)
            ent.Comp.AdditiveCoefficients.Remove((source, coefficient.Key));

        foreach (var modifier in mods.FlatReductions)
            ent.Comp.AdditiveModifiers.Remove((source, modifier.Key));
    }

    /// <summary>
    /// Will reduce the damage on the entity by <see cref="amount"/> as a percentage of the current damage.
    /// </summary>
    public DamageSpecifier HealPercent(
        Entity<DamageableComponent?> ent,
        FixedPoint2 amount,
        ProtoId<DamageGroupPrototype>? group = null,
        bool ignoreResistances = true,
        EntityUid? origin = null)
    {
        var damageChange = new DamageSpecifier();

        if (!_damageableQuery.Resolve(ent, ref ent.Comp, false) || amount >= 0)
            return damageChange;

        // Calculate the total amount that we're about to heal
        var currentDamage = group == null ? GetPositiveDamage((ent, ent.Comp)) : GetPositiveDamage((ent, ent.Comp), group.Value);
        var healAmount = (FixedPoint2)((double)currentDamage.GetTotal() * (double)amount / 100.0);
        healAmount = FixedPoint2.Min(healAmount, 0);

        // Get our total damage, or heal if we're below a certain amount.
        if (!TryGetDamageGreaterThan((ent, ent.Comp), -healAmount, out var damage, group))
            return ChangeDamage(ent, -damage, ignoreResistances, false, origin);

        // make sure damageChange has the same damage types as damage
        damageChange.DamageDict.EnsureCapacity(damage.DamageDict.Count);
        foreach (var type in damage.DamageDict.Keys)
        {
            damageChange.DamageDict.Add(type, FixedPoint2.Zero);
        }

        var remaining = -healAmount;
        var keys = damage.DamageDict.Keys.ToList();

        var count = keys.Count;

        // Iterate backwards since we're removing items.
        for (var i = count - 1; i >= 0; i--)
        {
            var type = keys[i];
            // This is the amount we're trying to heal
            var heal = (FixedPoint2)((double)damage.DamageDict[type] * (double)-amount / 100.0) + FixedPoint2.Epsilon + damageChange.DamageDict[type];
            heal = FixedPoint2.Max(heal, 0);

            if (heal >= remaining)
            {
                // Don't remove more than we can remove. Prevents us from healing more than we'd expect...
                damageChange.DamageDict[type] -= remaining;
                remaining = FixedPoint2.Zero;
                break;
            }

            remaining -= heal;
            damageChange.DamageDict[type] -= heal;
        }

        return ChangeDamage(ent, damageChange, ignoreResistances, false, origin);
    }
}
