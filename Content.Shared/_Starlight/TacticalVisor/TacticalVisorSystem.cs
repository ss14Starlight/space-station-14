using System.Text.RegularExpressions;
using Content.Shared.Access.Systems;
using Content.Shared.Actions;
using Content.Shared.Clothing.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Emp;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Verbs;

namespace Content.Shared._Starlight.TacticalVisor;

/// <summary>Handles visor power controls and reads the wearer's ID and condition for the HUD.</summary>
public sealed partial class TacticalVisorSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedIdCardSystem _cards = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MobThresholdSystem _thresholds = default!;
    [Dependency] private ItemToggleSystem _toggle = default!;

    private static readonly Regex LineBreaks = new(@"\r\n|[\r\n\f\u0085\u2028\u2029]");

    [SubscribeLocalEvent]
    private void OnRefreshHud(Entity<InventoryComponent> ent, ref RefreshEquipmentHudEvent<TacticalVisorDisplayComponent> args)
        => _inventory.RelayEvent(ent, ref args);

    /// <summary>Checks that the visor occupies a compatible clothing slot on this wearer.</summary>
    public bool IsWornBy(Entity<TransformComponent?> visor, EntityUid wearer)
    {
        if (!Resolve(visor, ref visor.Comp, logMissing: false))
            return false;

        return visor.Comp.ParentUid == wearer && IsWorn(visor);
    }

    private bool IsWorn(Entity<TransformComponent?> visor)
        => TryComp<ClothingComponent>(visor, out var clothing)
            && _inventory.InSlotWithAnyFlags((visor.Owner, visor.Comp, null), clothing.Slots);

    /// <summary>Used for squad reports on the server and visible allied markers on the client.</summary>
    public TacticalVisorCondition ReadCondition(Entity<MobStateComponent?> wearer)
    {
        if (!Resolve(wearer, ref wearer.Comp, logMissing: false))
            return TacticalVisorCondition.Unknown;

        return wearer.Comp.CurrentState switch
        {
            MobState.Dead => TacticalVisorCondition.Dead,
            MobState.Critical or MobState.SoftCritical => TacticalVisorCondition.Critical,
            MobState.Alive when IsHurt(wearer) => TacticalVisorCondition.Hurt,
            MobState.Alive => TacticalVisorCondition.Healthy,
            _ => TacticalVisorCondition.Unknown,
        };
    }

    private bool IsHurt(EntityUid wearer)
    {
        var damage = _damageable.GetTotalDamage(wearer);
        if (damage <= 0 || !TryComp<MobThresholdsComponent>(wearer, out var thresholds)
            || !_thresholds.TryGetNextState(wearer, MobState.Alive, out var next, thresholds))
            return false;

        // Health alerts are private to the wearer. Match HumanHealth's 0–4 scale, where POOR starts at 2.
        var limit = _thresholds.GetThresholdForState(wearer, next.Value, thresholds);
        return limit > 0 && MathF.Round((damage / limit).Float() * 4) >= 2;
    }

    /// <summary>Reads the equipped ID or returns the localized fallback name and assignment.</summary>
    public (string Name, string Job) ReadIdentity(Entity<InventoryComponent?> wearer)
    {
        string? name = null;
        string? job = null;
        // A borrowed card in a hand or pocket is not the wearer's registered ID.
        if (Resolve(wearer, ref wearer.Comp, logMissing: false)
            && _inventory.TryGetSlotEntity(wearer.Owner, "id", out var id, wearer.Comp)
            && _cards.TryGetIdCard(id.Value, out var card))
        {
            name = card.Comp.FullName;
            job = card.Comp.LocalizedJobTitle;
        }

        return (string.IsNullOrWhiteSpace(name) ? Loc.GetString("tactical-visor-unregistered") : LineBreaks.Replace(name, " "),
            string.IsNullOrWhiteSpace(job) ? Loc.GetString("tactical-visor-no-assignment") : LineBreaks.Replace(job, " "));
    }

    [SubscribeLocalEvent]
    private void OnCheckAction(Entity<TacticalVisorComponent> ent, ref ToggleClothingCheckEvent args)
        => args.Cancelled |= !IsWornBy(ent.Owner, args.User);

    [SubscribeLocalEvent]
    private void OnActivateAttempt(Entity<TacticalVisorComponent> ent, ref ItemToggleActivateAttemptEvent args)
    {
        // The clothing action belongs to the wearer. A multitool scan is initiated by the operator.
        if (args.User == null || !IsWorn(ent.Owner))
        {
            args.Cancelled = true;
            args.Popup = Loc.GetString("tactical-visor-wear-first");
        }
        else if (HasComp<EmpDisabledComponent>(ent))
        {
            args.Cancelled = true;
            args.Popup = Loc.GetString("tactical-visor-emp-lockout");
        }
    }

    [SubscribeLocalEvent]
    private void OnToggled(Entity<TacticalVisorComponent> ent, ref ItemToggledEvent args)
    {
        if (TryComp<ToggleClothingComponent>(ent, out var clothing))
            _actions.SetToggled(clothing.ActionEntity, args.Activated);
    }

    [SubscribeLocalEvent]
    private void OnEmp(Entity<TacticalVisorComponent> ent, ref EmpPulseEvent args)
    {
        args.Affected = true;
        args.Disabled = true;
        _toggle.TryDeactivate(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<TacticalVisorComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !IsWornBy(ent.Owner, args.User))
            return;

        var user = args.User;
        var enable = !ent.Comp.FilterEnabled;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString(enable ? "tactical-visor-enable-filter" : "tactical-visor-disable-filter"),
            Act = () =>
            {
                if (!IsWornBy(ent.Owner, user))
                    return;

                ent.Comp.FilterEnabled = enable;
                Dirty(ent);
            },
        });
    }
}
