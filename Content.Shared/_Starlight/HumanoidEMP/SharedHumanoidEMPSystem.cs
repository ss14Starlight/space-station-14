using Content.Shared._FarHorizons.Silicons.HumanoidEMP;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;

namespace Content.Shared._Starlight.HumanoidEMP;

public abstract partial class SharedHumanoidEMPSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;

    /// <summary>
    /// Scales the combined EMP damage from the body and its parts by the square root of the pulse strength.
    /// </summary>
    public void ApplyDamage(Entity<DamageableComponent?> ent, DamageSpecifier baseDamage, int empStrength)
    {
        if (!Resolve(ent, ref ent.Comp, logMissing: false))
            return;

        _damageable.TryChangeDamage(ent, baseDamage * Math.Sqrt(empStrength), ignoreResistances: true);
    }

    /// <summary>
    /// Combines the effects of every tier at or below the pulse strength.
    /// </summary>
    public static HumanoidEMPEffect ResolveThresholds(Dictionary<int, HumanoidEMPEffect> thresholds, int empStrength)
    {
        var result = new HumanoidEMPEffect();
        foreach (var (threshold, effect) in thresholds)
        {
            if (threshold <= empStrength)
                result += effect;
        }

        return result;
    }
}
