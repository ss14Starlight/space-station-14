using Content.Shared.Mind;
using Content.Shared.Silicons.Borgs.Components;

// ReSharper disable CheckNamespace
namespace Content.Shared.Silicons.Borgs;

public abstract partial class SharedBorgSystem
{
    /// <summary>
    /// Sets which mind was asked for borging consent and hasn't accepted yet, or null once it has.
    /// </summary>
    public void SetUnconfirmedMind(Entity<BorgBrainComponent?> brain, EntityUid? mind)
    {
        if (Resolve(brain, ref brain.Comp, false))
            brain.Comp.UnconfirmedMind = mind;
    }

    /// <summary>
    /// Whether the mind that was asked for borging consent can still accept, meaning it never left the brain
    /// and nobody else was put in the chassis in the meantime.
    /// </summary>
    public bool CanAcceptBorging(Entity<MindComponent?> mind, EntityUid brain)
    {
        if (!Resolve(mind, ref mind.Comp, false) || mind.Comp.OwnedEntity != brain)
            return false;

        return !_container.TryGetContainingContainer(brain, out var container)
            || !_mind.TryGetMind(container.Owner, out _, out _);
    }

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
