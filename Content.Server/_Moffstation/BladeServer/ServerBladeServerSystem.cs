using Content.Server._Moffstation.Power.EntitySystems;
using Content.Shared._Moffstation.BladeServer;

namespace Content.Server._Moffstation.BladeServer;

/// This system extends <see cref="BladeServerSystem"/> with sever-only power interactions.
public sealed partial class ServerBladeServerSystem : BladeServerSystem
{
    [Dependency] private InnerCableSystem _innerCable = default!;

    protected override void SetSlotPower(Entity<BladeServerRackComponent> entity, BladeSlot slot, bool powered)
    {
        base.SetSlotPower(entity, slot, powered);

        if (slot.Slot.ContainerSlot?.ID is not { } containerId)
            return;

        _innerCable.SetInnerProviderContainerConnectable(entity.Owner, containerId, powered);
    }
}
