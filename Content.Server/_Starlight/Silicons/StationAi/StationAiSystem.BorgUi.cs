using Content.Shared._Starlight.Silicons.Borgs;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Popups;
using Content.Shared.UserInterface;

// ReSharper disable CheckNamespace

namespace Content.Server.Silicons.StationAi;

public sealed partial class StationAiSystem
{
    [SubscribeLocalEvent]
    private void OnBorgInterfaceMessageAttempt(ref BoundUserInterfaceMessageAttempt args)
    {
        if (!args.UiKey.Equals(BorgUiKey.Key) || !IsStationAiBorgUiActor(args.Actor, args.Target))
            return;

        if (args.Message is CloseBoundInterfaceMessage)
            return;

        if (!_player.TryGetSessionByEntity(args.Actor, out _)
            || !CanUseBorgInterface((args.Actor, null), (args.Target, null)))
        {
            args.Cancel();
            return;
        }

        var lockdownToggle = args.Message is BorgToggleLockdownBuiMessage;
        var engagingLockdown = lockdownToggle && !HasComp<BorgLockdownComponent>(args.Target);
        if (engagingLockdown && !CanStationAiToggleBorgLockdown((args.Target, null)))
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
            || (lockdownToggle && !CanStationAiToggleBorgLockdown((args.Target, null))))
            args.Cancel();
    }
}
