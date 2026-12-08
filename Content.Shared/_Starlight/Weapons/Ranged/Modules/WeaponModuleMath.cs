using System.Linq;

namespace Content.Shared._Starlight.Weapons.Ranged.Modules;

/// <summary>
/// Turns a set of installed modules into per-stat multipliers. Pure, so it can be unit tested and tuned.
/// </summary>
public static class WeaponModuleMath
{
    public readonly record struct Entry(string Category, IReadOnlyDictionary<WeaponModuleStat, float> Modifiers, float Mass);

    public readonly record struct Settings(
        float MaxImprovement,
        float[] CategoryFalloff,
        float FreeMass,
        float MassPenaltyFactor,
        float MassPenaltyExponent,
        float MaxMassPenalty);

    public sealed class Result
    {
        /// <summary>
        /// Net change per stat, positive is better. Improvements are capped, drawbacks and the mass penalty are not.
        /// </summary>
        public readonly Dictionary<WeaponModuleStat, float> Net = [];

        public float TotalMass;
        public float MassPenalty;

        public float Get(WeaponModuleStat stat) => Net.GetValueOrDefault(stat);
    }

    /// <summary>
    /// Every stat, in display order.
    /// </summary>
    public static readonly WeaponModuleStat[] AllStats =
    {
        WeaponModuleStat.MinAngle,
        WeaponModuleStat.MaxAngle,
        WeaponModuleStat.AngleIncrease,
        WeaponModuleStat.AngleDecay,
        WeaponModuleStat.CameraRecoil,
        WeaponModuleStat.FireRate,
        WeaponModuleStat.ProjectileSpeed,
        WeaponModuleStat.WieldDelay,
    };

    /// <summary>
    /// Stats the mass penalty is subtracted from.
    /// </summary>
    public static readonly WeaponModuleStat[] MassPenalized =
    {
        WeaponModuleStat.AngleIncrease,
        WeaponModuleStat.AngleDecay,
        WeaponModuleStat.CameraRecoil,
    };

    public static Result Compute(IReadOnlyList<Entry> modules, Settings settings)
    {
        var result = new Result();
        var bonus = new Dictionary<WeaponModuleStat, float>();
        var drawback = new Dictionary<WeaponModuleStat, float>();

        foreach (var group in modules.GroupBy(m => m.Category))
        {
            var index = 0;
            foreach (var module in group.OrderByDescending(m => m.Modifiers.Values.Where(v => v > 0).Sum()))
            {
                var weight = index < settings.CategoryFalloff.Length ? settings.CategoryFalloff[index] : 0f;
                index++;

                foreach (var (stat, value) in module.Modifiers)
                {
                    if (value > 0)
                        bonus[stat] = bonus.GetValueOrDefault(stat) + value * weight;
                    else
                        drawback[stat] = drawback.GetValueOrDefault(stat) + value;
                }
            }
        }

        foreach (var module in modules)
        {
            result.TotalMass += module.Mass;
        }

        var excess = MathF.Max(0f, result.TotalMass - settings.FreeMass);
        result.MassPenalty = excess > 0
            ? MathF.Min(settings.MaxMassPenalty, settings.MassPenaltyFactor * MathF.Pow(excess, settings.MassPenaltyExponent))
            : 0f;

        foreach (var (stat, value) in bonus)
        {
            result.Net[stat] = MathF.Min(value, settings.MaxImprovement);
        }

        foreach (var (stat, value) in drawback)
        {
            result.Net[stat] = result.Get(stat) + value;
        }

        if (result.MassPenalty > 0)
        {
            foreach (var stat in MassPenalized)
            {
                result.Net[stat] = result.Get(stat) - result.MassPenalty;
            }
        }

        return result;
    }

    /// <summary>
    /// Whether a larger value of the stat is better.
    /// </summary>
    public static bool HigherIsBetter(WeaponModuleStat stat)
        => stat is WeaponModuleStat.FireRate or WeaponModuleStat.ProjectileSpeed or WeaponModuleStat.AngleDecay;

    /// <summary>
    /// Multiplier for a base value given a net change from <see cref="Compute"/>.
    /// </summary>
    public static float Multiplier(WeaponModuleStat stat, float net)
        => HigherIsBetter(stat)
            ? MathF.Max(0.1f, 1f + net)
            : MathF.Max(0.05f, 1f - net);
}
