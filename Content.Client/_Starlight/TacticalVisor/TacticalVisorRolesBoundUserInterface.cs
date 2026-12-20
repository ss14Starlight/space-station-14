using Content.Shared._Starlight.TacticalVisor;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Starlight.TacticalVisor;

[UsedImplicitly]
public sealed class TacticalVisorRolesBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private TacticalVisorRolesWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<TacticalVisorRolesWindow>();
        _window.OrderIssued += SendPredictedMessage;
        Update();
    }

    /// <inheritdoc/>
    public override void Update()
    {
        if (PlayerManager.LocalEntity is { } wearer
            && EntMan.TryGetComponent<TacticalVisorTrackerComponent>(wearer, out var tracker) && tracker.Visor == Owner)
            _window?.SetMembers(tracker.Contacts);
    }
}
