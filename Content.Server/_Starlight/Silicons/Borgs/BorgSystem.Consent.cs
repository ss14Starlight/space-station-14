using Content.Shared.Mind;
using Content.Shared.Silicons.Borgs.Components;

// ReSharper disable CheckNamespace
namespace Content.Server.Silicons.Borgs;

public sealed partial class BorgSystem
{
    /// <summary>
    /// Whether the mind that was asked for borging consent can still accept, meaning it never left the brain.
    /// </summary>
    public bool CanAcceptBorging(EntityUid brain, MindComponent mind)
        => mind.OwnedEntity == brain;

    /// <summary>
    /// Whether the mind that was asked for borging consent can still refuse. It may already be in the chassis,
    /// since reinstalling the brain before the player answers moves them there.
    /// </summary>
    public bool CanRefuseBorging(EntityUid brain, MindComponent mind)
    {
        if (mind.OwnedEntity is not { } owned)
            return false;

        return owned == brain
            || (TryComp<BorgChassisComponent>(owned, out var chassis) && chassis.BrainEntity == brain);
    }
}
