using System.Numerics;
using Content.Shared._Starlight.Blackstar;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Charges.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Hands;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Blackstar;

public sealed partial class BlackstarAirstrikeSystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedChargesSystem _charges = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;

    [Dependency] private EntityQuery<ActionComponent> _actionQuery = default!;
    [Dependency] private EntityQuery<BlackstarSupportRadioComponent> _radioQuery = default!;

    private const BlackstarConfirmationKey ConfirmKey = BlackstarConfirmationKey.Key;

    [SubscribeLocalEvent]
    private void OnGetActions(Entity<BlackstarSupportRadioComponent> radio, ref GetItemActionsEvent args)
    {
        if (!args.InHands)
            return;

        args.AddAction(ref radio.Comp.ActionEntity, radio.Comp.Action);
        Dirty(radio);
    }

    [SubscribeLocalEvent]
    private void OnDesignate(Entity<BlackstarSupportRadioComponent> radio, ref BlackstarAirstrikeActionEvent args)
    {
        var comp = radio.Comp;
        if (args.Handled || args.Action.Owner != comp.ActionEntity || comp.Transmission != null || comp.ConfirmingUser != null)
            return;

        var prototype = _prototypes.Index<EntityPrototype>(args.Strike);
        if (!prototype.TryComp(out BlackstarAirstrikeComponent? profile, _factory))
            return;

        if (prototype.TryComp(out BlackstarRunComponent? run, _factory))
        {
            DesignateRun(radio, run, args);
            return;
        }

        if (!ValidateRadio(radio, args.Performer, args.Target, out var target))
            return;

        // A quick click can arrive before the first targeting frame is rendered.
        BeginSpotting(args.Performer, radio, false);
        if (!comp.RequiresConfirmation)
        {
            args.Handled = StartTransmission(radio, args.Performer, args.Target);
            return;
        }

        if (!_ui.TryOpenUi(radio.Owner, ConfirmKey, args.Performer))
            return;

        comp.PendingTarget = args.Target;
        comp.ConfirmedImpact = target.Impact;
        comp.ConfirmingUser = args.Performer;
        _ui.SetUiState(radio.Owner, ConfirmKey,
            new BlackstarConfirmationState(++comp.ConfirmationId, profile.Radius, profile.Warning.TotalSeconds));
        args.Handled = true;
    }

    private void OnConfirmationClosed(Entity<BlackstarSupportRadioComponent> radio, ref BoundUIClosedEvent args)
    {
        if (radio.Comp.ConfirmingUser != args.Actor)
            return;

        radio.Comp.ConfirmingUser = null;
        ClearTransmission(radio.Comp);
        _ui.SetUiState(radio.Owner, ConfirmKey, null);
    }

    private void OnConfirm(Entity<BlackstarSupportRadioComponent> radio, ref BlackstarConfirmMessage args)
    {
        var comp = radio.Comp;
        var user = args.Actor;
        if (comp.ConfirmingUser != user || args.Id != comp.ConfirmationId || comp.Transmission != null
            || comp.PendingTarget is not { } cursor || comp.ConfirmedImpact is not { } impact
            || !_ui.IsUiOpen(radio.Owner, ConfirmKey, user))
            return;

        // Consume the prompt before starting the do-after, including instant transmissions.
        _ui.CloseUi(radio.Owner, ConfirmKey, user);
        if (!_actionQuery.TryComp(comp.ActionEntity, out var action) || action.AttachedEntity != user || !action.Enabled
            || !ValidateRadio(radio, user, cursor, out var target))
            return;

        if (impact != target.Impact)
        {
            _popup.PopupEntity(Loc.GetString("blackstar-moab-changed"), user, user);
            return;
        }

        StartTransmission(radio, user, cursor, confirmedImpact: impact);
    }

    private bool StartTransmission(Entity<BlackstarSupportRadioComponent> radio,
        EntityUid user,
        EntityCoordinates cursor,
        Vector2? runHeading = null,
        MapCoordinates? confirmedImpact = null)
    {
        var comp = radio.Comp;
        var transmission = new DoAfterArgs(EntityManager,
            user,
            comp.TransmissionTime,
            new BlackstarTransmitEvent(),
            radio,
            used: radio)
        {
            NeedHand = true,
            BreakOnMove = true,
            BreakOnDamage = true,
            CancelDuplicate = false,
        };

        // Instant do-afters can raise OnTransmit before TryStartDoAfter returns.
        comp.PendingTarget = cursor;
        comp.ConfirmedImpact = confirmedImpact;
        comp.RunHeading = runHeading;
        if (!_doAfter.TryStartDoAfter(transmission, out comp.Transmission))
        {
            ClearTransmission(comp);
            return false;
        }

        _audio.PlayPvs(comp.TransmitSound, radio);
        return true;
    }

    [SubscribeLocalEvent]
    private void OnDrop(Entity<BlackstarSupportRadioComponent> radio, ref GotUnequippedHandEvent args)
    {
        if (radio.Comp.ConfirmingUser is { } user)
            _ui.CloseUi(radio.Owner, ConfirmKey, user);

        StopSpotting(args.User, radio.Owner);

        // NeedHand watches the active hand. This radio may have been in the other hand.
        if (_doAfter.GetStatus(radio.Comp.Transmission) == DoAfterStatus.Running)
            _doAfter.Cancel(radio.Comp.Transmission);

        ClearTransmission(radio.Comp);
        radio.Comp.RunCenter = null;
    }

    private static void ClearTransmission(BlackstarSupportRadioComponent radio)
    {
        radio.Transmission = null;
        radio.PendingTarget = null;
        radio.ConfirmedImpact = null;
        radio.RunHeading = null;
    }

    private bool ValidateRadio(Entity<BlackstarSupportRadioComponent> radio,
        EntityUid user,
        EntityCoordinates cursor,
        out BlackstarTarget target)
    {
        target = default;
        string? error;
        if (!CanOperate(user, radio.Owner))
            error = "blackstar-radio-hold";
        else if (_charges.IsEmpty(radio.Owner))
            error = "blackstar-radio-empty";
        else if (_timing.CurTime < radio.Comp.ReadyAt)
        {
            var seconds = Math.Ceiling((radio.Comp.ReadyAt - _timing.CurTime).TotalSeconds);
            _popup.PopupEntity(Loc.GetString("blackstar-radio-cooldown", ("seconds", seconds)), user, user);
            return false;
        }
        else if (!cursor.IsValid(EntityManager) || cursor.EntityId != Transform(user).MapUid)
            error = "blackstar-radio-planet";
        else
            error = _targeting.GetTargetError(user, _transform.ToMapCoordinates(cursor), radio.Comp, out target);

        if (error == null)
            return true;

        _popup.PopupEntity(Loc.GetString(error), user, user);
        return false;
    }

    [SubscribeLocalEvent]
    private void OnTransmit(Entity<BlackstarSupportRadioComponent> radio, ref BlackstarTransmitEvent args)
    {
        var comp = radio.Comp;
        if (args.Handled || comp.Transmission != args.DoAfter.Id || comp.PendingTarget is not { } cursor)
            return;

        args.Handled = true;
        var heading = comp.RunHeading;
        var confirmed = comp.ConfirmedImpact;
        ClearTransmission(comp);

        var user = args.User;
        if (args.Cancelled || comp.ActionEntity is not { } actionId || !_actionQuery.TryComp(actionId, out var action) || !action.Enabled
            || action.AttachedEntity != user || _actions.GetEvent(actionId) is not BlackstarAirstrikeActionEvent ev
            || !ValidateRadio(radio, user, cursor, out var target))
            return;

        if (comp.RequiresConfirmation && confirmed != target.Impact)
        {
            _popup.PopupEntity(Loc.GetString("blackstar-moab-changed"), user, user);
            return;
        }

        TryLaunch(user, radio.Owner, cursor.EntityId, ev.Strike, target, heading);
    }

    private bool TrySpendRadioCharge(EntityUid source)
    {
        if (!_radioQuery.TryComp(source, out var radio) || !_charges.TryUseCharge(source))
            return false;

        radio.ReadyAt = _timing.CurTime + radio.Cooldown;
        _actions.SetCooldown(radio.ActionEntity, radio.Cooldown);
        Dirty(source, radio);
        _audio.PlayPvs(radio.AcknowledgeSound, source);
        return true;
    }
}
