using Content.Client.Shuttles.UI;
using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared._Starlight.Shuttles.Events;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components; // Starlight
using Content.Shared.Shuttles.Events;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.Shuttles.BUI;

[UsedImplicitly]
public sealed class IFFConsoleBoundUserInterface : BoundUserInterface
{
    [ViewVariables]
    private IFFConsoleWindow? _window;

    public IFFConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindowCenteredLeft<IFFConsoleWindow>();
        _window.ShowIFF += SendIFFMessage;
        _window.SetDesignation += SendDesignationMessage; // Starlight
        _window.ShowVessel += SendVesselMessage; // Starlight
        _window.SetColor += SendColorMessage; // Starlight
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is not IFFConsoleBoundUserInterfaceState bState)
            return;

        _window?.UpdateState(bState);
    }

    private void SendIFFMessage(bool obj)
    {
        SendMessage(new IFFShowIFFMessage()
        {
            Show = obj,
        });
    }

    // Starlight - start
    private void SendVesselMessage(bool show)
    {
        SendMessage(new IFFShowVesselMessage { Show = show });
    }

    private void SendColorMessage(string colorHex)
    {
        SendMessage(new IFFSetColorMessage { ColorHex = colorHex });
    }
    // Starlight - end

    // Starlight - start
    private void SendDesignationMessage(IFFDesignation designation)
    {
        SendMessage(new IFFSetDesignationMessage
        {
            Designation = designation,
        });
    }
    // Starlight - end

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _window?.Close();
            _window = null;
        }
    }
}
