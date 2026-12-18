using Content.Shared._ES.Sparks.Components;

// ReSharper disable once CheckNamespace
namespace Content.Shared._ES.Sparks;

public sealed partial class ESSparksSystem
{
    /// <summary>
    /// Starts a new spark cooldown for the source if its current cooldown has elapsed
    /// or <paramref name="respectCooldown"/> is false.
    /// </summary>
    public bool TryStartSparkCooldown(EntityUid source, bool respectCooldown = true)
    {
        var cooldown = EnsureComp<ESSparkCooldownComponent>(source);
        if (respectCooldown && _timing.CurTime - cooldown.LastSparkTime < cooldown.SparkDelay)
            return false;

        cooldown.LastSparkTime = _timing.CurTime;
        return true;
    }
}
