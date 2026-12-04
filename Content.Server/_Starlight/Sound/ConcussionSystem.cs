using Content.Shared._Starlight.Sound;
using Content.Shared.Explosion.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;

namespace Content.Server._Starlight.Sound;

public sealed partial class ConcussionSystem : SharedConcussionSystem
{
    [Dependency] private MobStateSystem _mobState = default!;

    private static readonly TimeSpan CleanupInterval = TimeSpan.FromSeconds(1);

    private const float MinStrength = 0.08f;
    private const float HelmetShield = 0.5f;

    private TimeSpan _nextCleanup;

    /// <summary>
    /// Concusses every listener standing inside or right next to the given blast.
    /// </summary>
    public void OnExplosion(ExplosionVisualsComponent blast)
    {
        var query = EntityQueryEnumerator<HearingPressureComponent, MobStateComponent>();
        while (query.MoveNext(out var uid, out var hearing, out var mobState))
        {
            if (_mobState.IsDead(uid, mobState))
                continue;

            var strength = GetStrength(uid, blast);
            if (hearing.SealedHelmet)
                strength *= 1f - HelmetShield;

            if (strength < MinStrength)
                continue;

            var comp = EnsureComp<ConcussionComponent>(uid);
            if (strength <= GetCurrent(comp))
                continue;

            comp.Strength = strength;
            comp.Start = Timing.CurTime;
            comp.Hold = 1f + (3f * strength);
            comp.Fade = 4f + (10f * strength);
            Dirty(uid, comp);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (Timing.CurTime < _nextCleanup)
            return;

        _nextCleanup = Timing.CurTime + CleanupInterval;

        var query = EntityQueryEnumerator<ConcussionComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (GetCurrent(comp) <= 0f)
                RemCompDeferred<ConcussionComponent>(uid);
        }
    }
}
