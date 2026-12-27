using Content.Shared.Mind;
using Content.Shared.Silicons.Borgs.Components;

// ReSharper disable CheckNamespace
namespace Content.Shared.Silicons.Borgs;

public abstract partial class SharedBorgSystem
{
    /// <summary>
    /// Whether the mind that was asked for borging consent can still accept, meaning it never left the brain.
    /// </summary>
    public bool CanAcceptBorging(Entity<MindComponent?> mind, EntityUid brain)
        => Resolve(mind, ref mind.Comp, false) && mind.Comp.OwnedEntity == brain;

    /// <summary>
    /// Whether the mind that was asked for borging consent can still refuse. It may already be in the chassis,
    /// since reinstalling the brain before the player answers moves them there.
    /// </summary>
    public bool CanRefuseBorging(Entity<MindComponent?> mind, EntityUid brain)
    {
        if (!Resolve(mind, ref mind.Comp, false) || mind.Comp.OwnedEntity is not { } owned)
            return false;

        return owned == brain
            || (TryComp<BorgChassisComponent>(owned, out var chassis) && chassis.BrainEntity == brain);
    }
}
