using Content.Server._Starlight.Medical.Body.Systems;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Sound.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared._Starlight.Medical.Components;
using Content.Shared._Starlight.Sleepiness.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.Medical.Systems;

public sealed partial class RegenerativeSleepSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IRobustRandom _random = default!;

    private bool CanHealPassive(EntityUid uid)
    {
        if (!_mobState.IsAlive(uid)) return false;
        if (!HasComp<SleepingComponent>(uid)) return true;

        var playerRequestedSleep = HasComp<PlayerRequestedSleepComponent>(uid);
        var hasSleepinessInducedSleep = HasComp<SleepinessInducedSleepComponent>(uid);
        if (!playerRequestedSleep && !hasSleepinessInducedSleep)
            return false;

        if (_statusEffects.HasEffectComp<ForcedSleepingStatusEffectComponent>(uid))
            return false;

        if (!_statusEffects.HasEffectComp<SleepinessStatusEffectComponent>(uid))
            return true;

        if (!_statusEffects.TryGetTime(uid, "StatusEffectSleepiness", out var effect) ||
            effect.EndEffectTime is not { } endTime)
            return false;

        return true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<RegenerativeSleepComponent>();
        while (query.MoveNext(out var uid, out var regenerativeSleep))
        {
            var sleeping = HasComp<SleepingComponent>(uid);
            var holder = GetHolder(uid);
            var canHeal = CanHealPassive(uid);
            var selfHealing = canHeal && sleeping && HasHealableDamage(uid, regenerativeSleep);
            var holderHealing = canHeal && holder != null && HasHealableDamage(holder.Value, regenerativeSleep);
            SyncSnoreAudio(uid, regenerativeSleep, selfHealing || holderHealing);

            if (regenerativeSleep.NextHeal > curTime)
                continue;

            regenerativeSleep.NextHeal = curTime + regenerativeSleep.UpdateInterval;

            if (selfHealing)
                Heal(uid, uid, regenerativeSleep);

            if (holderHealing && holder is { } holderUid)
                Heal(holderUid, uid, regenerativeSleep);

            if ((selfHealing || holderHealing) && curTime >= regenerativeSleep.NextPurr)
            {
                regenerativeSleep.NextPurr = curTime + TimeSpan.FromSeconds(_random.NextFloat(
                    (float) regenerativeSleep.MinPurrInterval.TotalSeconds,
                    (float) regenerativeSleep.MaxPurrInterval.TotalSeconds));
                _audio.PlayPvs(regenerativeSleep.PurrSound, uid,
                    regenerativeSleep.PurrSound.Params.WithVariation(0.125f));
                _popup.PopupEntity(Loc.GetString(regenerativeSleep.PurrPopup), uid);
            }
        }
    }

    private void SyncSnoreAudio(EntityUid uid, RegenerativeSleepComponent regenerativeSleep, bool purring)
    {
        if (!TryComp<SpamEmitSoundComponent>(uid, out var snore))
        {
            regenerativeSleep.StashedSnore = null;
            return;
        }

        if (purring && (snore.PopUp != null || snore.Sound != null))
        {
            regenerativeSleep.StashedSnore ??= (snore.PopUp, snore.Sound);
            snore.PopUp = null;
            snore.Sound = null;
            Dirty(uid, snore);
        }
        else if (!purring && regenerativeSleep.StashedSnore is { } stashed)
        {
            snore.PopUp = stashed.Popup;
            snore.Sound = stashed.Sound;
            regenerativeSleep.StashedSnore = null;
            Dirty(uid, snore);
        }
    }

    private EntityUid? GetHolder(EntityUid uid)
    {
        if (!_container.TryGetContainingContainer((uid, null, null), out var container)
            || !_hands.IsHolding((container.Owner, null), uid))
            return null;

        return container.Owner;
    }

    private bool HasHealableDamage(EntityUid uid, RegenerativeSleepComponent regenerativeSleep)
    {
        if (!TryComp<DamageableComponent>(uid, out var damageable))
            return false;

        if (regenerativeSleep.BleedHealPerUpdate > 0
            && TryComp<BloodstreamComponent>(uid, out var bloodstream)
            && bloodstream.BleedAmount > 0)
            return true;

        if (!TryComp<InjurableComponent>(uid, out var injurable))
            return false;

        var heal = -regenerativeSleep.HealingPerUpdate;
        var positive = _damageable.GetPositiveDamage((uid, damageable));

        bool HasHealable(ProtoId<DamageTypePrototype> type) =>
            _damageable.SupportsTypeForEntity(injurable, type)
            && positive.DamageDict.TryGetValue(type, out var current)
            && current > FixedPoint2.Zero;

        bool HasHealableGroup(ProtoId<DamageGroupPrototype> groupId)
        {
            if (!_prototypeManager.TryIndex(groupId, out var group))
                return false;

            foreach (var type in group.DamageTypes)
            {
                if (HasHealable(type))
                    return true;
            }

            return false;
        }

        foreach (var (type, amount) in heal.DamageDict)
        {
            if (amount < FixedPoint2.Zero && HasHealable(type))
                return true;
        }

        foreach (var (groupId, amount) in heal.DamageGroupDict)
        {
            if (amount < FixedPoint2.Zero && HasHealableGroup(groupId))
                return true;
        }

        var mixMax = heal.MixMax;
        if (mixMax != null && mixMax.Value < FixedPoint2.Zero)
        {
            foreach (var type in mixMax.Types)
            {
                if (HasHealable(type))
                    return true;
            }

            foreach (var groupId in mixMax.Groups)
            {
                if (HasHealableGroup(groupId))
                    return true;
            }
        }

        return false;
    }

    private void Heal(EntityUid target, EntityUid origin, RegenerativeSleepComponent regenerativeSleep)
    {
        _damageable.TryChangeDamage(target, -regenerativeSleep.HealingPerUpdate, true, origin: origin);
        _bloodstream.TryModifyBleedAmount(target, -regenerativeSleep.BleedHealPerUpdate);
    }
}
