using Content.Client.Eui;
using Content.Shared._Starlight.Genetics.Admin;
using Content.Shared.Eui;
using JetBrains.Annotations;

namespace Content.Client._Starlight.Genetics.UI.Admin;

[UsedImplicitly]
public sealed class GeneticsAdminEui : BaseEui
{
    private readonly GeneticsAdminWindow _window = new();

    public GeneticsAdminEui()
    {
        _window.OnMessage += SendMessage;
        _window.OnClose += () => SendMessage(new CloseEuiMessage());
    }

    public override void Opened() => _window.OpenCentered();

    public override void Closed() => _window.Close();

    public override void HandleState(EuiStateBase state)
    {
        if (state is GeneticsAdminEuiState cast)
            _window.SetState(cast);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        if (msg is GeneticsAdminResultMessage result)
            _window.HandleResult(result);
    }
}
