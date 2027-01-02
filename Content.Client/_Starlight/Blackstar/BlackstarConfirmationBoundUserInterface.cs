using Content.Shared._Starlight.Blackstar;
using Robust.Client.UserInterface;

namespace Content.Client._Starlight.Blackstar;

public sealed class BlackstarConfirmationBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private BlackstarConfirmationWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<BlackstarConfirmationWindow>();
        _window.Confirm += id => SendMessage(new BlackstarConfirmMessage(id));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is BlackstarConfirmationState request)
            _window?.SetRequest(request);
    }
}
