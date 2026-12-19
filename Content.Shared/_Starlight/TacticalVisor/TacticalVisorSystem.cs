using System.Text.RegularExpressions;
using Content.Shared.Access.Systems;
using Content.Shared.Actions;
using Content.Shared.Clothing.Components;
using Content.Shared.Emp;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Verbs;

namespace Content.Shared._Starlight.TacticalVisor;

/// <summary>Handles the worn visor's power controls and reads the ID shown on both the HUD and squad roster.</summary>
public sealed partial class TacticalVisorSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedIdCardSystem _cards = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private ItemToggleSystem _toggle = default!;

    private static readonly Regex LineBreaks = new(@"\r\n|[\r\n\f\u0085\u2028\u2029]");

    [SubscribeLocalEvent]
    private void OnRefreshHud(Entity<InventoryComponent> ent, ref RefreshEquipmentHudEvent<TacticalVisorDisplayComponent> args)
        => _inventory.RelayEvent(ent, ref args);

    public bool IsWornBy(EntityUid visor, EntityUid wearer)
        => Transform(visor).ParentUid == wearer
            && TryComp<ClothingComponent>(visor, out var clothing)
            && _inventory.InSlotWithAnyFlags(visor, clothing.Slots);

    public (string Name, string Job) ReadIdentity(EntityUid wearer)
    {
        string? name = null;
        string? job = null;
        // A borrowed card in a hand or pocket is not the wearer's registered ID.
        if (_inventory.TryGetSlotEntity(wearer, "id", out var id)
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
        => args.Cancelled |= !IsWornBy(ent, args.User);

    [SubscribeLocalEvent]
    private void OnActivateAttempt(Entity<TacticalVisorComponent> ent, ref ItemToggleActivateAttemptEvent args)
    {
        if (args.User is not { } user || !IsWornBy(ent, user))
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
        if (!args.CanAccess || !args.CanInteract || !IsWornBy(ent, args.User))
            return;

        var user = args.User;
        var enable = !ent.Comp.FilterEnabled;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString(enable ? "tactical-visor-enable-filter" : "tactical-visor-disable-filter"),
            Act = () =>
            {
                if (!IsWornBy(ent, user))
                    return;

                ent.Comp.FilterEnabled = enable;
                Dirty(ent);
            },
        });
    }
}
