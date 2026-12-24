// ReSharper disable CheckNamespace
namespace Content.Client.UserInterface.Controls;

public sealed partial class ConfirmButton
{
    /// <summary>Cancel the pending click and its timers before handing control of Disabled back to the caller.</summary>
    internal void ResetConfirmation(bool disabled)
    {
        _nextCooldown = null;
        _nextReset = null;
        IsConfirming = false;
        base.Text = Text;
        Disabled = disabled;
        DrawModeChanged();
    }
}
