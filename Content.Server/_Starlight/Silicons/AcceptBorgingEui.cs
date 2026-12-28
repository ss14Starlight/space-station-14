using Content.Server.EUI;
using Content.Server.Silicons.Borgs;
using Content.Shared._Starlight.Silicons.Borgs;
using Content.Shared.Eui;
using Content.Shared.Mind;

namespace Content.Server._Starlight.Silicons;

public sealed class AcceptBorgingEui(EntityUid brain, EntityUid mindId, MindComponent mind, BorgSystem borgingSys) : BaseEui
{
    private readonly EntityUid _brain = brain;
    private readonly EntityUid _mindId = mindId;
    private readonly MindComponent _mind = mind;
    private readonly BorgSystem _borgingSystem = borgingSys;

    public override void Opened()
    {
        base.Opened();
        _borgingSystem.SetUnconfirmedMind(_brain, _mindId);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (msg is not AcceptBorgingChoiceMessage choice
        ||choice.Button != AcceptBorgingUiButton.Accept)
        {
            Close();

            // The player may have left the borg while the window was open.
            if (_borgingSystem.CanRefuseBorging((_mindId, _mind), _brain))
                _borgingSystem.OpenGhostRole(_brain, _mindId, _mind);

            return;
        }

        _borgingSystem.SetUnconfirmedMind(_brain, null);

        // Transferring the mind regardless would kick out whoever is in the chassis now.
        if (_borgingSystem.CanAcceptBorging((_mindId, _mind), _brain))
            _borgingSystem.TransferMindToChassis(_brain, _mindId, _mind);

        Close();
    }
}
