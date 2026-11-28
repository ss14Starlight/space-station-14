using Content.Server._Starlight.Achievement;
using Content.Shared.Clumsy;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Execution;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Starlight.Execution;

public sealed partial class GunExecutionSystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedExecutionSystem _execution = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IComponentFactory _componentFactory = default!;
    [Dependency] private AchievementSystem _achievement = default!;

    public override void Initialize() => base.Initialize();

    private void ShowExecutionPopup(string internalLocString, string externalLocString, EntityUid attacker, EntityUid victim, EntityUid weapon)
    {
        _popup.PopupEntity(GetPopupMessage(internalLocString, attacker, victim, weapon), attacker, attacker, PopupType.MediumCaution);
        ShowExecutionExternalPopup(externalLocString, attacker, victim, weapon);
    }

    private void ShowExecutionExternalPopup(string locString, EntityUid attacker, EntityUid victim, EntityUid weapon)
    {
        _popup.PopupEntity(GetPopupMessage(locString, attacker, victim, weapon), attacker, Filter.PvsExcept(attacker), true, PopupType.MediumCaution);
    }

    private string GetPopupMessage(string locString, EntityUid attacker, EntityUid victim, EntityUid weapon)
    {
        return Loc.GetString(locString, ("attacker", Identity.Entity(attacker, EntityManager)), ("victim", Identity.Entity(victim, EntityManager)), ("weapon", weapon));
    }

    [SubscribeLocalEvent]
    private void OnExecutionDoAfterGun(Entity<GunComponent> ent, ref ExecutionDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Used == null || args.Target == null)
            return;

        var component = ent.Comp;
        var attacker = args.User;
        var weapon = args.Used.Value;
        var victim = args.Target.Value;

        if (!_execution.CanBeExecutedWithGun(weapon, victim, attacker))
            return;

        // Check if any systems want to block our shot
        var prevention = new ShotAttemptedEvent
        {
            User = attacker,
            Used = (weapon, component),
        };

        RaiseLocalEvent(weapon, ref prevention);
        if (prevention.Cancelled)
            return;

        RaiseLocalEvent(attacker, ref prevention);
        if (prevention.Cancelled)
            return;

        // Not sure what this is for but gunsystem uses it so ehhh
        var attemptEv = new AttemptShootEvent(attacker, null);
        RaiseLocalEvent(weapon, ref attemptEv);

        if (attemptEv.Cancelled)
        {
            if (attemptEv.Message != null)
                _popup.PopupClient(attemptEv.Message, weapon, attacker);
            return;
        }

        // Take some ammunition for the shot (one bullet)
        var fromCoordinates = Transform(attacker).Coordinates;
        var ev = new TakeAmmoEvent(1, new List<(EntityUid? Entity, IShootable Shootable)>(), fromCoordinates, attacker);
        RaiseLocalEvent(weapon, ev);

        // Check if there's any ammo left
        if (ev.Ammo.Count <= 0)
        {
            _audio.PlayEntity(component.SoundEmpty, Filter.Pvs(weapon), weapon, true, AudioParams.Default);
            ShowExecutionExternalPopup("execution-popup-gun-empty", attacker, victim, weapon);
            return;
        }

        // Information about the ammo like damage
        var damage = new DamageSpecifier();

        // Get some information from IShootable
        var ammoUid = ev.Ammo[0].Entity;
        switch (ev.Ammo[0].Shootable)
        {
            case CartridgeAmmoComponent cartridge:
                var prototype = _prototypeManager.Index<EntityPrototype>(cartridge.Prototype);

                // Support hitscans in cartridges
                if (prototype.TryComp<HitscanAmmoComponent>(out _, _componentFactory) &&
                    prototype.TryComp<HitscanBasicDamageComponent>(out var hitscanDamage, _componentFactory))
                {
                    damage = hitscanDamage.Damage;
                }

                if (prototype.TryComp<ProjectileComponent>(out var projectileA, _componentFactory))
                    damage = projectileA.Damage;

                if (prototype.TryComp<ProjectileSpreadComponent>(out var projectileSpreaderA, _componentFactory))
                    damage *= projectileSpreaderA.Count;

                // Expend the cartridge
                cartridge.Spent = true;
                _appearance.SetData(ammoUid!.Value, AmmoVisuals.Spent, true);
                Dirty(ammoUid.Value, cartridge);
                break;

            case AmmoComponent:
                if (TryComp<ProjectileComponent>(ammoUid, out var projectileB))
                    damage = projectileB.Damage;

                Del(ammoUid);
                break;

            case HitscanAmmoComponent:
                if (TryComp<HitscanBasicDamageComponent>(ammoUid, out var basicDamage))
                    damage = basicDamage.Damage;
                break;

            default:
                throw new ArgumentOutOfRangeException();
        }

        // Clumsy people have a chance to shoot themselves
        if (HasComp<ClumsyComponent>(attacker) && !component.ClumsyProof && _random.Prob(0.33333333f))
        {
            ShowExecutionPopup("execution-popup-gun-clumsy-internal", "execution-popup-gun-clumsy-external", attacker, victim, weapon);

            // You shoot yourself with the gun (no damage multiplier)
            _damageable.TryChangeDamage(attacker, damage, origin: attacker);
            _audio.PlayEntity(component.SoundGunshot, Filter.Pvs(weapon), weapon, true, AudioParams.Default);
            return;
        }

        if (damage.GetTotal() <= 10 && attacker == victim)
            _achievement.QueueUnlockAchievement(victim, "really_with_that");

        var settings = _execution.GetExecutionSettings(weapon);

        // Gun successfully fired, deal damage
        _damageable.TryChangeDamage(victim, damage * settings.DamageMultiplier, true);
        _audio.PlayEntity(component.SoundGunshot, Filter.Pvs(weapon), weapon, false, AudioParams.Default);

        if (attacker != victim)
            ShowExecutionPopup(settings.CompleteInternalGunExecutionMessage, settings.CompleteExternalGunExecutionMessage, attacker, victim, weapon);
        else
            ShowExecutionPopup(settings.CompleteInternalSelfGunExecutionMessage, settings.CompleteExternalSelfGunExecutionMessage, attacker, victim, weapon);

        args.Handled = true;
    }
}
