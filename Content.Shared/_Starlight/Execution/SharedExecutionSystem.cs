using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Content.Shared.Tools;
using Content.Shared.Tools.Components;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Prototypes;

// ReSharper disable CheckNamespace
namespace Content.Shared.Execution;

public sealed partial class SharedExecutionSystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private SharedToolSystem _tool = default!;

    private static readonly ProtoId<ToolQualityPrototype> SlicingQuality = "Slicing";

    /// <summary>
    /// Settings used for weapons that can execute but have no <see cref="ExecutionComponent"/>.
    /// </summary>
    private static readonly ExecutionComponent DefaultExecution = new();

    /// <summary>
    /// Returns the execution settings of the weapon, or the defaults if it has none.
    /// </summary>
    public ExecutionComponent GetExecutionSettings(EntityUid weapon)
        => CompOrNull<ExecutionComponent>(weapon) ?? DefaultExecution;

    /// <summary>
    /// True if the weapon uses the Starlight execution flow instead of the upstream one.
    /// </summary>
    public bool HasStarlightExecution(EntityUid weapon)
        => HasComp<GunComponent>(weapon) || _tool.HasQuality(weapon, SlicingQuality);

    public bool CanBeExecutedWithMelee(EntityUid weapon, EntityUid victim, EntityUid user)
    {
        if (!CanBeExecuted(victim, user))
            return false;

        if (!TryComp<ToolComponent>(weapon, out var tool) || !_tool.HasQuality(weapon, SlicingQuality, tool))
            return false;

        // We must be able to actually hurt people with the weapon
        if (!TryComp<MeleeWeaponComponent>(weapon, out var melee) || melee.Damage.GetTotal() <= FixedPoint2.Zero)
            return false;

        return true;
    }

    public bool CanBeExecutedWithGun(EntityUid weapon, EntityUid victim, EntityUid user)
    {
        if (!CanBeExecuted(victim, user))
            return false;

        // We must be able to actually fire the gun
        if (!TryComp<GunComponent>(weapon, out var gun) || !_gun.CanShoot(gun))
            return false;

        if (_appearance.TryGetData(weapon, AmmoVisuals.BoltClosed, out bool boltClosed) && !boltClosed)
            return false;

        return true;
    }

    [SubscribeLocalEvent]
    private void OnGetInteractionVerbsMelee(Entity<ToolComponent> ent, ref GetVerbsEvent<UtilityVerb> args)
    {
        if (args.Hands == null || args.Using == null || !args.CanAccess || !args.CanInteract ||
            !_tool.HasQuality(ent, SlicingQuality, ent.Comp))
            return;

        var attacker = args.User;
        var weapon = args.Using.Value;
        var victim = args.Target;

        if (!CanBeExecutedWithMelee(weapon, victim, attacker))
            return;

        args.Verbs.Add(CreateExecutionVerb(attacker, victim, () => TryStartMeleeExecutionDoAfter(weapon, victim, attacker)));
    }

    [SubscribeLocalEvent]
    private void OnGetInteractionVerbsGun(Entity<GunComponent> ent, ref GetVerbsEvent<UtilityVerb> args)
    {
        if (args.Hands == null || args.Using == null || !args.CanAccess || !args.CanInteract)
            return;

        var attacker = args.User;
        var weapon = args.Using.Value;
        var victim = args.Target;

        if (!CanBeExecutedWithGun(weapon, victim, attacker))
            return;

        args.Verbs.Add(CreateExecutionVerb(attacker, victim, () => TryStartGunExecutionDoAfter(weapon, victim, attacker)));
    }

    private UtilityVerb CreateExecutionVerb(EntityUid attacker, EntityUid victim, Action act)
    {
        var self = attacker == victim;
        return new UtilityVerb
        {
            Act = act,
            Impact = LogImpact.High,
            Text = Loc.GetString(self ? "suicide-verb-name" : "execution-verb-name"),
            Message = Loc.GetString(self ? "suicide-verb-message" : "execution-verb-message"),
        };
    }

    private void TryStartMeleeExecutionDoAfter(EntityUid weapon, EntityUid victim, EntityUid attacker)
    {
        if (!CanBeExecutedWithMelee(weapon, victim, attacker))
            return;

        var settings = GetExecutionSettings(weapon);

        if (attacker == victim)
            ShowPredictedExecutionPopup(settings.InternalSelfExecutionMessage, settings.ExternalSelfExecutionMessage, attacker, victim, weapon);
        else
            ShowPredictedExecutionPopup(settings.InternalMeleeExecutionMessage, settings.ExternalMeleeExecutionMessage, attacker, victim, weapon);

        StartExecutionDoAfter(weapon, victim, attacker, settings.DoAfterDuration);
    }

    private void TryStartGunExecutionDoAfter(EntityUid weapon, EntityUid victim, EntityUid attacker)
    {
        if (!CanBeExecutedWithGun(weapon, victim, attacker))
            return;

        if (!TryComp<GunComponent>(weapon, out var gunComponent))
            return;

        var shotAttempted = new ShotAttemptedEvent
        {
            User = attacker,
            Used = (weapon, gunComponent),
        };
        RaiseLocalEvent(weapon, ref shotAttempted);
        if (shotAttempted.Cancelled)
        {
            if (shotAttempted.Message != null)
                _popup.PopupClient(shotAttempted.Message, weapon, attacker);
            return;
        }

        var settings = GetExecutionSettings(weapon);

        if (attacker == victim)
            ShowPredictedExecutionPopup(settings.InternalSelfGunExecutionMessage, settings.ExternalSelfGunExecutionMessage, attacker, victim, weapon);
        else
            ShowPredictedExecutionPopup(settings.InternalGunExecutionMessage, settings.ExternalGunExecutionMessage, attacker, victim, weapon);

        StartExecutionDoAfter(weapon, victim, attacker, settings.GunDoAfterDuration);
    }

    private void StartExecutionDoAfter(EntityUid weapon, EntityUid victim, EntityUid attacker, float duration)
    {
        var doAfter = new DoAfterArgs(EntityManager, attacker, duration, new ExecutionDoAfterEvent(), weapon, target: victim, used: weapon)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    [SubscribeLocalEvent]
    private void OnMeleeExecutionDoAfter(Entity<ToolComponent> ent, ref ExecutionDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Used == null || args.Target == null)
            return;

        if (!TryComp<MeleeWeaponComponent>(ent, out var melee))
            return;

        var attacker = args.User;
        var victim = args.Target.Value;
        var weapon = args.Used.Value;

        if (!CanBeExecutedWithMelee(weapon, victim, attacker))
            return;

        var settings = GetExecutionSettings(weapon);

        if (attacker == victim)
        {
            if (!TryComp<DamageableComponent>(victim, out var damageable))
                return;

            _audio.PlayPredicted(melee.HitSound, victim, victim);
            _suicide.ApplyLethalDamage((victim, damageable), melee.Damage);
            ShowPredictedExecutionPopup(settings.CompleteInternalSelfExecutionMessage, settings.CompleteExternalSelfExecutionMessage, victim, victim, weapon);
        }
        else
        {
            _damageable.TryChangeDamage(victim, melee.Damage * settings.DamageMultiplier, true);
            ShowPredictedExecutionPopup(settings.CompleteInternalMeleeExecutionMessage, settings.CompleteExternalMeleeExecutionMessage, attacker, victim, weapon);
        }

        args.Handled = true;
    }

    /// <summary>
    /// Shows the internal message to the attacker and the external one to everyone else around.
    /// </summary>
    public void ShowPredictedExecutionPopup(string internalLocString, string externalLocString, EntityUid attacker, EntityUid victim, EntityUid weapon)
    {
        var internalMsg = Loc.GetString(internalLocString, ("attacker", Identity.Entity(attacker, EntityManager)), ("victim", Identity.Entity(victim, EntityManager)), ("weapon", weapon));
        var externalMsg = Loc.GetString(externalLocString, ("attacker", Identity.Entity(attacker, EntityManager)), ("victim", Identity.Entity(victim, EntityManager)), ("weapon", weapon));
        _popup.PopupPredicted(internalMsg, externalMsg, attacker, attacker, PopupType.MediumCaution);
    }
}
