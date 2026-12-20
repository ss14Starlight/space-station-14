using Robust.Client.UserInterface.Controls;

namespace Content.Client._Starlight.Chat;

// TL;DR: this avoids an engine PR.

[Virtual]
public class ChatOutputPanel : OutputPanel
{
    protected override void UIScaleChanged()
    {
        base.UIScaleChanged();
        Resized();
    }
}
