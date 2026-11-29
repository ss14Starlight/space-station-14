using Content.Shared._Starlight.Cyberspace.Contracts;
using Robust.Client.UserInterface;

namespace Content.Client._Starlight.Cyberspace.UI;

public sealed partial class CyberContractsBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private CyberContractsWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<CyberContractsWindow>();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is CyberContractsBuiState contracts)
            _window?.Update(contracts);
    }
}
