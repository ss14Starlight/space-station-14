using Content.Shared._ES.Sparks.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Power.Components;

// ReSharper disable once CheckNamespace
namespace Content.Shared._ES.Sparks;

public sealed partial class ESSparksSystem
{
    /// <summary>
    /// Starts a new spark cooldown for the source if its current cooldown has elapsed
    /// or <paramref name="respectCooldown"/> is false.
    /// </summary>
    public bool TryStartSparkCooldown(Entity<ESSparkCooldownComponent?> source, bool respectCooldown = true)
    {
        if (!Resolve(source.Owner, ref source.Comp, logMissing: false))
            source.Comp = EnsureComp<ESSparkCooldownComponent>(source.Owner);

        var cooldown = source.Comp;
        if (respectCooldown && _timing.CurTime - cooldown.LastSparkTime < cooldown.SparkDelay)
            return false;

        cooldown.LastSparkTime = _timing.CurTime;
        return true;
    }

    /// <summary>
    /// Checks whether the net damage from a single event reaches the configured spark threshold.
    /// </summary>
    public static bool MeetsSparkDamageThreshold(DamageChangedEvent damage, FixedPoint2 threshold) => damage.DamageDelta is { } delta && delta.GetTotal() >= threshold;

    /// <summary>
    /// APC-powered sources can spark while powered and drawing a positive load.
    /// </summary>
    public bool HasPowerForSparks(Entity<SharedApcPowerReceiverComponent?> source) => !_powerReceiver.ResolveApc(source.Owner, ref source.Comp) || (source.Comp.Powered && source.Comp.Load > 0f);
}
