using Content.Shared._Starlight.Silicons.Borgs;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Emag.Systems;
using Content.Shared.Popups;
using Content.Shared.UserInterface;

// ReSharper disable CheckNamespace

namespace Content.Server.Silicons.StationAi;

public sealed partial class StationAiSystem
{
    [Dependency] private EmagSystem _borgUiEmag = default!;

    [SubscribeLocalEvent]
    private void OnBorgInterfaceCheckRange(
        Entity<BorgChassisComponent> entity,
        ref BoundUserInterfaceCheckRangeEvent args)
    {
        if (!args.UiKey.Equals(BorgUiKey.Key) || !IsStationAiBorgUiActor(args.Actor.Owner, entity.Owner))
            return;

        args.Result = CanUseBorgInterface(args.Actor.Owner, entity.Owner)
            ? BoundUserInterfaceRangeResult.Pass
            : BoundUserInterfaceRangeResult.Fail;
    }

    [SubscribeLocalEvent]
    private void OnBorgInterfaceMessageAttempt(ref BoundUserInterfaceMessageAttempt args)
    {
        if (!args.UiKey.Equals(BorgUiKey.Key) || !IsStationAiBorgUiActor(args.Actor, args.Target))
            return;

        if (args.Message is CloseBoundInterfaceMessage)
            return;

        if (!_player.TryGetSessionByEntity(args.Actor, out _)
            || !CanUseBorgInterface(args.Actor, args.Target))
        {
            args.Cancel();
            return;
        }

        var lockdownToggle = args.Message is BorgToggleLockdownBuiMessage;
        var engagingLockdown = lockdownToggle && !HasComp<BorgLockdownComponent>(args.Target);
        if (engagingLockdown && _borgUiEmag.CheckFlag(args.Target, EmagType.Interaction))
        {
            _popups.PopupEntity(
                Loc.GetString("borg-transponder-emagged-disabled-popup"),
                args.Target,
                args.Actor,
                PopupType.LargeCaution);
            args.Cancel();
            return;
        }

        if (!IsBorgInterfaceMessageAllowed(args.Message)
            || (lockdownToggle && !CanStationAiToggleBorgLockdown(args.Target)))
            args.Cancel();
    }

    private bool IsStationAiBorgUiActor(EntityUid actor, EntityUid target)
        => HasComp<StationAiHeldComponent>(actor)
            || (actor == target && IsStationAiShuntedInto(target));
}
