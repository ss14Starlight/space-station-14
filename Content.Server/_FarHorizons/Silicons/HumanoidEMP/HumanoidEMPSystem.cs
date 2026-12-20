using Content.Server._FarHorizons.Silicons.Glitching;
using Content.Server.Hands.Systems;
using Content.Server.Stunnable;
using Content.Shared._FarHorizons.Silicons.HumanoidEMP;
using Content.Shared._Starlight.HumanoidEMP;
using Content.Shared.Emp;
using Content.Shared.Movement.Systems;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Timing;

namespace Content.Server._FarHorizons.Silicons.HumanoidEMP;

public sealed partial class HumanoidEMPSystem : SharedHumanoidEMPSystem
{
    [Dependency] private StunSystem _stunSystem = default!;
    [Dependency] private MovementModStatusSystem _movementMod = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private GlitchingSystem _glitching = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HumanoidEMPComponent, EmpPulseEvent>(OnHumanoidEMP);
        InitializeInspect();
    }

    private void OnHumanoidEMP(Entity<HumanoidEMPComponent> ent, ref EmpPulseEvent args)
    {
        if (args.Strength <= 0 || (args.Disabled && !ent.Comp.ApplyWhenDisabled) || _timing.CurTime < ent.Comp.NextEffect) // Starlight
            return;

        ent.Comp.NextEffect = _timing.CurTime + ent.Comp.EffectCooldown;

        // Starlight start
        // Combine body and part damage before applying the strength multiplier.
        var damage = ent.Comp.BaseDamage;
        var effect = ResolveThresholds(ent.Comp.Thresholds, args.Strength);
        GatherBodyEffects(ent.Owner, args.Strength, ref effect, ref damage);

        ApplyDamage(ent.Owner, damage, args.Strength);
        ApplyEffect(ent, effect);
        // Starlight end
    }

    public void ApplyEffect(EntityUid ent, HumanoidEMPEffect effect)
    {
        // Starlight begin
        if (effect.KnockdownAmount > TimeSpan.Zero)
            _stunSystem.TryKnockdown(ent, effect.KnockdownAmount, false, true, false, true);
        if (effect.StunAmount > TimeSpan.Zero)
            _stunSystem.TryAddStunDuration(ent, effect.StunAmount);
        // Starlight end
        foreach (var statusEffect in effect.AdditionalEffects)
            _status.TryAddStatusEffectDuration(ent, statusEffect.Key, out _, statusEffect.Value);

        if (effect.SlowdownAmount > TimeSpan.Zero) // Starlight
            _movementMod.TryAddMovementSpeedModDuration(ent, MovementModStatusSystem.FlashSlowdown, effect.SlowdownAmount, effect.WalkSpeedModifier, effect.SprintSpeedModifier); // Starlight
        foreach (var hand in effect.DropItemsFrom)
            _hands.TryDrop(ent, hand, checkActionBlocker: false, doDropInteraction: true); // Starlight

        if (effect.GlitchDuration <= TimeSpan.Zero) return;
        var rampTime = effect.GlitchDuration / 4;
        _glitching.ApplyGlitch(ent, effect.GlitchDuration, rampTime);
    }
}
