using Content.Shared._FarHorizons.Silicons.IPC.Components;
using Content.Shared.Damage.Components;
using Content.Shared.DoAfter;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Traits.Assorted;
using Content.Shared.Verbs;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Shared._FarHorizons.Silicons.IPC;

public abstract partial class SharedIPCSystem
{
    protected virtual void SetupRevive() { }

    private void AddReviveVerbs(GetVerbsEvent<Verb> ev)
    {
        if (!ev.CanInteract || !ev.CanAccess || !ev.CanComplexInteract ||
            !TryComp<IPCReviveComponent>(ev.Target, out var revive) ||
            !TryComp<IPCLockComponent>(ev.Target, out var lockComp) ||
            lockComp.Lock.Locked ||
            !revive!.RebootButton ||
            !_state.IsDead(ev.Target))
            return;

        var verb = new Verb
        {
            Text = Loc.GetString(revive.RebootButtonLabel),
            Category = new(revive.RebootButtonSubmenuLabel, revive.RebootButtonSubmenuIcon),
            Icon = new SpriteSpecifier.Texture(new ResPath(revive.RebootButtonIcon)),
            Act = () => StartReboot((ev.Target, revive), ev.User),
        };

        ev.Verbs.Add(verb);
    }

    public void StartReboot(Entity<IPCReviveComponent> ent, EntityUid user)
    {
        if (!ent.Comp.RebootButton)
            return;

        if (!TryComp<DamageableComponent>(ent, out var damageableComponent) ||
            !_mobThreshold.TryGetThresholdForState(ent, MobState.Dead, out var thresholdDead) ||
            _damageable.GetTotalDamage(ent.Owner) > thresholdDead ||
            !BatteryHasCharge(ent))
        {
            _popup.PopupPredicted(Loc.GetString(ent.Comp.CantReviveMessage), ent, user);
            _audio.PlayPredicted(ent.Comp.RebootFailSound, ent, user);
            return;
        }

        _popup.PopupPredicted(Loc.GetString(ent.Comp.RebootingMessage), ent, user);
        _audio.PlayPredicted(ent.Comp.RebootSound, ent, user);

        if (ent.Comp.RebootTime == TimeSpan.Zero)
            FinishReboot(ent, user);
        else
        {
            _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, ent, ent.Comp.RebootTime, new IPCRebootDoAfterEvent(), ent)
            {
                Hidden = false,
                NeedHand = false,
                BreakOnMove = true,
                BreakOnWeightlessMove = true,
                BreakOnDamage = true,
                CancelDuplicate = true,
                RequireCanInteract = false,
            });
        }
    }

    protected void FinishReboot(Entity<IPCReviveComponent> ent, EntityUid? user)
    {
        var dead = false;
        var hasPlayer = false;

        if (TryComp<UnrevivableComponent>(ent, out var unrevivable))
        {
            _popup.PopupPredicted(Loc.GetString(unrevivable.ReasonMessage), ent, user);
            return;
        }

        if (TryComp<DamageableComponent>(ent, out var damageableComponent) &&
            _mobThreshold.TryGetThresholdForState(ent, MobState.Dead, out var thresholdDead) &&
            _mobThreshold.TryGetThresholdForState(ent, MobState.Critical, out var thresholdCrit))
        {
            if (_damageable.GetTotalDamage(ent.Owner) < thresholdCrit)
                _state.ChangeMobState(ent, MobState.Alive);
            else if (_damageable.GetTotalDamage(ent.Owner) < thresholdDead)
                _state.ChangeMobState(ent, MobState.Critical);
        }
        else
            dead = true;

        if (_mind.TryGetMind(ent, out _, out var mind) &&
            _player.TryGetSessionById(mind.UserId, out var playerSession))
        {
            hasPlayer = true;

            if (mind.CurrentEntity != ent)
            {
                OpenReturnToBodyEui(mind, playerSession);
            }
        }

        var sound = dead || !hasPlayer
            ? ent.Comp.RebootFailSound
            : ent.Comp.RebootSuccessSound;
        _audio.PlayPredicted(sound, ent, user);
    }

    protected virtual void OpenReturnToBodyEui(MindComponent mind, ICommonSession session) { }
}
