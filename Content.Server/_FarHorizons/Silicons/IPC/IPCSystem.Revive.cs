using Content.Server.Ghost;
using Content.Shared._FarHorizons.Silicons.IPC.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Medical;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Power.Components;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Server._FarHorizons.Silicons.IPC;

public sealed partial class IPCSystem
{
    protected override void SetupRevive()
    {
        base.SetupRevive();

        SubscribeLocalEvent<IPCReviveComponent, TargetBeforeDefibrillatorZapsEvent>(OnBeforeZap);
        SubscribeLocalEvent<IPCReviveComponent, IPCRebootDoAfterEvent>(OnReviveDoAfter);
        SubscribeLocalEvent<IPCReviveComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<IPCReviveComponent, MobStateChangedEvent>(OnStateChanged);
    }

    private void OnReviveDoAfter(Entity<IPCReviveComponent> ent, ref IPCRebootDoAfterEvent args)
    {
        if (args.Cancelled)
            return;

        FinishReboot(ent, null);
    }

    protected override void OpenReturnToBodyEui(MindComponent mind, ICommonSession session) =>
        _euiManager.OpenEui(new ReturnToBodyEui(mind, _mind, _player), session);

    private void OnBeforeZap(Entity<IPCReviveComponent> ent, ref TargetBeforeDefibrillatorZapsEvent args)
    {
        if (args.Cancelled ||
            !TryComp<DefibrillatorComponent>(args.Defib, out var defib))
            return;

        if (ent.Comp.DefibDamage != null)
            _damageable.TryChangeDamage(ent.Owner, ent.Comp.DefibDamage);

        if (ent.Comp.DefibBatteryDrain && _powerCell.TryGetBatteryFromEntityOrSlot(ent.Owner, out var battery) && TryComp<BatteryComponent>(battery, out var batterycomp))
        {
            _electrocution.TryDoElectrocution(args.EntityUsingDefib, ent, defib.ZapDamage, defib.WritheDuration, true, ignoreInsulation: true);
            _battery.SetCharge((battery.Value, batterycomp), 0);
        }

        _audio.PlayPvs(defib.ZapSound, args.Defib);
        args.Cancel();
    }


    private void OnDamageChanged(Entity<IPCReviveComponent> ent, ref DamageChangedEvent args)
    {
        if (ent.Comp.DamageSoundEnt != null && !IsDamaged(ent, args.Damageable))
        {
            _audio.Stop(ent.Comp.DamageSoundEnt);
            ent.Comp.DamageSoundEnt = null;
        } else if (ent.Comp.DamageSoundEnt == null && IsDamaged(ent, args.Damageable) && !_state.IsDead(ent))
        {
            if (!TryComp<IPCBatteryComponent>(ent, out var battery) || battery.Playing == null)
                ent.Comp.DamageSoundEnt = _audio.PlayPvs(ent.Comp.DamagedSound, ent);
        }
    }

    private void OnStateChanged(Entity<IPCReviveComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead && ent.Comp.DamageSoundEnt != null)
        {
            _audio.Stop(ent.Comp.DamageSoundEnt);
            ent.Comp.DamageSoundEnt = null;
        }
    }

    public bool IsDamaged(Entity<IPCReviveComponent> ent, DamageableComponent? damageable) =>
        Resolve(ent, ref damageable) && _damageable.GetTotalDamage(ent.Owner) >= ent.Comp.DamagedThreshold.Min &&
            (ent.Comp.DamagedThreshold.Max == null || _damageable.GetTotalDamage(ent.Owner) <= ent.Comp.DamagedThreshold.Max);
}
