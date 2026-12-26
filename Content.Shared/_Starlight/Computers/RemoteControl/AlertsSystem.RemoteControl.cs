// ReSharper disable CheckNamespace

namespace Content.Shared.Alert;

public abstract partial class AlertsSystem
{
    public bool ActivateAlert(EntityUid alertOwner, EntityUid user, AlertPrototype alert)
    {
        if (alert.ClickEvent is not { } clickEvent)
            return false;

        clickEvent.Handled = false;
        clickEvent.User = user;
        clickEvent.AlertId = alert.ID;
        RaiseLocalEvent(alertOwner, (object)clickEvent, true);
        return clickEvent.Handled;
    }
}
