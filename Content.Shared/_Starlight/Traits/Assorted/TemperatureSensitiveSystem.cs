using Content.Shared._Starlight.Medical.Damage;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Temperature.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Traits.Assorted;

public sealed partial class TemperatureSensitiveSystem : EntitySystem
{
    private static readonly ProtoId<DamageTypePrototype> ColdDamageType = "Cold";

    [SubscribeLocalEvent]
    private void OnStartup(Entity<TemperatureSensitiveComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<TemperatureDamageComponent>(ent, out var temp))
            return;

        ent.Comp.OriginalHeatDamage = new DamageSpecifier(temp.HeatDamage);
        ent.Comp.OriginalColdDamage = new DamageSpecifier(temp.ColdDamage);
        temp.HeatDamage *= ent.Comp.HeatTemperatureMultiplier;
        temp.ColdDamage *= ent.Comp.ColdTemperatureMultiplier;

        ent.Comp.OriginalHeatThreshold = temp.HeatDamageThreshold;
        ent.Comp.OriginalColdThreshold = temp.ColdDamageThreshold;

        // Keeps a small gap so the shifted thresholds never cross each other.
        var heat = temp.HeatDamageThreshold - ent.Comp.HeatThresholdShift;
        var cold = temp.ColdDamageThreshold + ent.Comp.ColdThresholdShift;
        if (cold >= heat - 1f)
        {
            var middle = (temp.HeatDamageThreshold + temp.ColdDamageThreshold) / 2f;
            heat = MathF.Max(heat, middle + 0.5f);
            cold = MathF.Min(cold, middle - 0.5f);
        }

        temp.HeatDamageThreshold = heat;
        temp.ColdDamageThreshold = cold;
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<TemperatureSensitiveComponent> ent, ref ComponentShutdown args)
    {
        if (!TryComp<TemperatureDamageComponent>(ent, out var temp))
            return;

        if (ent.Comp.OriginalHeatDamage != null)
            temp.HeatDamage = ent.Comp.OriginalHeatDamage;

        if (ent.Comp.OriginalColdDamage != null)
            temp.ColdDamage = ent.Comp.OriginalColdDamage;

        if (ent.Comp.OriginalHeatThreshold != null)
            temp.HeatDamageThreshold = ent.Comp.OriginalHeatThreshold.Value;

        if (ent.Comp.OriginalColdThreshold != null)
            temp.ColdDamageThreshold = ent.Comp.OriginalColdThreshold.Value;
    }

    [SubscribeLocalEvent]
    private void OnDamageModify(EntityUid uid, TemperatureSensitiveComponent comp, DamageModifyEvent args)
        => args.Damage = DamageSpecifier.ApplyModifierSet(args.Damage, comp.Modifiers, args.ArmorPenetration, args.CanHeal);

    // Overcooling bypasses DamageModifyEvent, but still raises DamageAfterModifiersEvent.
    [SubscribeLocalEvent]
    private void OnColdDamage(EntityUid uid, ColdVulnerabilityComponent comp, DamageAfterModifiersEvent args)
    {
        if (!args.Damage.DamageDict.TryGetValue(ColdDamageType, out var cold) || cold <= 0)
            return;

        args.Damage = args.Damage.Clone();
        args.Damage.DamageDict[ColdDamageType] = cold * comp.Multiplier;
    }
}
