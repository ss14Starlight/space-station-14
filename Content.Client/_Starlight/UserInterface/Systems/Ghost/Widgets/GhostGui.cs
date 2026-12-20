// ReSharper disable CheckNamespace
using Content.Client.GameTicking.Managers;
using Content.Client.Stylesheets;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;

namespace Content.Client.UserInterface.Systems.Ghost.Widgets;

public sealed partial class GhostGui
{
    private Button? _roundSummaryButton;

    private int _lastShownMinutes = -1;
    private IEntityManager? _entityManager;
    private IGameTiming? _timing;

    public void SetReplayMode(bool replay, Action onRoundSummaryPressed)
    {
        // Added in code so the upstream XAML stays untouched.
        if (replay && _roundSummaryButton == null && GhostWarpButton.Parent is { } parent)
        {
            _roundSummaryButton = new Button
            {
                Text = Loc.GetString("replay-observer-round-summary-button"),
                StyleClasses = { StyleClass.ButtonOpenLeft },
            };
            _roundSummaryButton.OnPressed += _ => onRoundSummaryPressed();
            parent.AddChild(_roundSummaryButton);
            _roundSummaryButton.SetPositionInParent(GhostWarpButton.GetPositionInParent() + 1);
        }

        _roundSummaryButton?.Visible = replay;

        RespawnButton.Visible = !replay;
        ReturnToBodyButton.Visible = !replay;
        GhostRolesButton.Visible = !replay;

        GhostThemeButton.StyleClasses.Remove(replay ? StyleClass.ButtonOpenBoth : StyleClass.ButtonOpenRight);
        GhostThemeButton.StyleClasses.Add(replay ? StyleClass.ButtonOpenRight : StyleClass.ButtonOpenBoth);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (!Visible)
            return;

        _entityManager ??= IoCManager.Resolve<IEntityManager>();
        _timing ??= IoCManager.Resolve<IGameTiming>();

        var shiftTime = _timing.CurTime - _entityManager.System<ClientGameTicker>().RoundStartTimeSpan;
        var minutes = (int) shiftTime.TotalMinutes;

        if (minutes == _lastShownMinutes)
            return;

        _lastShownMinutes = minutes;
        ShiftTimeLabel.Text = Loc.GetString("ghost-gui-shift-time",
            ("hours", (int) shiftTime.TotalHours),
            ("minutes", shiftTime.Minutes));
    }
}
