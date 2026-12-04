using System.Linq;
using Content.Shared._Moffstation.BladeServer;
using Content.Shared.Input;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Input;

namespace Content.Client._Moffstation.BladeServer.UI;

[UsedImplicitly]
public sealed partial class BladeServerRackBoundUserInterface(EntityUid owner, Enum uiKey)
    : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IEntityManager _entityMan = default!;

    private ClientBladeServerSystem _bladeServer // Starlight edit - reviewdog
    {
        get
        {
            field ??= EntMan.System<ClientBladeServerSystem>();
            return field;
        }
    }

    private BladeServerRackWindow? _window;

    protected override void Open()
    {
        if (!EntMan.TryGetComponent<BladeServerRackComponent>(Owner, out var comp))
            return;

        base.Open();

        _window = this.CreateWindow<BladeServerRackWindow>();
        _window.OnBladeServerPressed += OnServerBladePressed;
        _window.OnEjectPressed += idx => SendPredictedMessage(new BladeServerRackEjectPressedMessage(idx));
        _window.OnInsertPressed += idx => SendPredictedMessage(new BladeServerRackInsertPressedMessage(idx));
        _window.OnPowerPressed += OnPowerPressed;

        _window.PopulateSlots(comp.BladeSlots.Select(it => (it.Item, IsPowered: it.IsPowerEnabled, it.Slot.Locked)));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (_window == null ||
            state is not BladeServerRackBoundUserInterfaceState cast)
            return;

        _window.PopulateSlots(cast.Slots.Select(it => (_entityMan.GetEntity(it.Entity), it.Powered, it.Locked)));
    }

    private void OnServerBladePressed(int slotIndex, GUIBoundKeyEventArgs args)
    {
        if (args.Function == EngineKeyFunctions.Use)
        {
            SendPredictedMessage(new BladeServerRackUseMessage(slotIndex));
            args.Handle();
        }
        else if (args.Function == ContentKeyFunctions.ActivateItemInWorld)
        {
            SendPredictedMessage(new BladeServerRackActivateInWorldMessage(slotIndex, alternate: false));
            args.Handle();
        }
        else if (args.Function == ContentKeyFunctions.AltActivateItemInWorld)
        {
            SendPredictedMessage(new BladeServerRackActivateInWorldMessage(slotIndex, alternate: true));
            args.Handle();
        }
        // Starlight begin - reviewdog
        else if ((args.Function == ContentKeyFunctions.ExamineEntity &&
                _bladeServer.TryExamine(Owner, slotIndex)) ||
                 (args.Function == EngineKeyFunctions.UseSecondary &&
                     _bladeServer.TryUseSecondary(Owner, slotIndex)))
            args.Handle();
        // Starlight end
    }

    private void OnPowerPressed(int slotIndex)
    {
        if (_bladeServer.IsSlotPowerEnabled(Owner, slotIndex) is not { } powered)
            return;

        SendPredictedMessage(new BladeServerRackPowerPressedMessage(slotIndex, !powered));
    }
}
