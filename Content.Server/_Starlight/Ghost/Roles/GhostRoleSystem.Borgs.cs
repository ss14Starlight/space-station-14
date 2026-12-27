using System.Diagnostics.CodeAnalysis;
using Content.Server._Starlight.Ghost.Roles.Components;
using Content.Server.Ghost.Roles.Components;
using Content.Shared.Body.Components;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Silicons.Borgs.Components;
using Robust.Shared.Containers;

// ReSharper disable CheckNamespace
namespace Content.Server.Ghost.Roles;

/// <summary>
/// A borg is two entities, a chassis and the brain inside it, and its player's mind sits in only one of them.
/// A mind added to an installed brain is moved to the chassis, ghosting whoever is already there. So a ghost role
/// on either entity must count as occupied while a player holds the other.
/// </summary>
public sealed partial class GhostRoleSystem
{
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private ToggleableGhostRoleSystem _toggleableGhostRole = default!;

    private void InitializeBorgs()
    {
        SubscribeLocalEvent<MindContainerComponent, MindAddedMessage>(OnBorgMindAdded);
        // SharedBorgSystem and StationAiSystem already use the more fitting components for this event.
        SubscribeLocalEvent<MetaDataComponent, MindRemovedMessage>(OnBorgMindRemoved);
        SubscribeLocalEvent<AbandonedBorgComponent, MobStateChangedEvent>(OnAbandonedBorgStateChanged);
        SubscribeLocalEvent<AbandonedBorgComponent, EntRemovedFromContainerMessage>(OnAbandonedBorgBrainRemoved);
    }

    /// <summary>
    /// Closes the ghost role, and any running raffle, on the other half of a borg that just gained a player.
    /// The half that gained the player closes its own role in <see cref="OnMindAdded"/>.
    /// </summary>
    private void OnBorgMindAdded(Entity<MindContainerComponent> ent, ref MindAddedMessage args)
    {
        RemComp<AbandonedBorgComponent>(ent);

        if (TryGetOtherBorgHalf(ent, out var other) && TryComp<GhostRoleComponent>(other, out var ghostRole))
            UnregisterGhostRole((other.Value, ghostRole));
    }

    /// <summary>
    /// Offers the brain of a borg whose player left the chassis for good, such as by ghosting.
    /// <see cref="OnMindRemoved"/> only covers a role on the entity that the mind left.
    /// </summary>
    private void OnBorgMindRemoved(Entity<MetaDataComponent> ent, ref MindRemovedMessage args)
    {
        if (!HasComp<BorgChassisComponent>(ent)
            || TerminatingOrDeleted(ent)
            || !TryGetOtherBorgHalf(ent, out var brain))
            return;

        // The brain is still installed, so this is a station AI going back to its core.
        // Only resume a role that its visit interrupted, don't switch on a brain that was off.
        if (IsMindMovingWithinBorg(ent, args.TransferEntity))
        {
            if (TryComp<GhostRoleComponent>(brain, out var interrupted)
                && !interrupted.Taken
                && HasComp<GhostTakeoverAvailableComponent>(brain))
                RegisterGhostRole((brain.Value, interrupted));

            return;
        }

        // A role on the chassis decides for itself whether to reopen.
        if (HasComp<GhostRoleComponent>(ent) && HasComp<GhostTakeoverAvailableComponent>(ent))
            return;

        // Nobody wants to join a wreck.
        if (TryComp<MobStateComponent>(ent, out var mobState) && mobState.CurrentState != MobState.Alive)
        {
            EnsureComp<AbandonedBorgComponent>(ent);
            return;
        }

        ReopenBrainRole(brain.Value);
    }

    private void OnAbandonedBorgStateChanged(Entity<AbandonedBorgComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Alive)
            return;

        RemComp<AbandonedBorgComponent>(ent);
        if (TryGetOtherBorgHalf(ent, out var brain))
            ReopenBrainRole(brain.Value);
    }

    private void OnAbandonedBorgBrainRemoved(Entity<AbandonedBorgComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (!TryComp<BorgChassisComponent>(ent, out var chassis) || args.Container.ID != chassis.BrainContainerId)
            return;

        RemComp<AbandonedBorgComponent>(ent);
        if (!TerminatingOrDeleted(args.Entity))
            ReopenBrainRole(args.Entity);
    }

    /// <summary>
    /// Reopens the ghost role that a borg brain already has, or switches a positronic brain back on.
    /// Does nothing to other brains, since those belong to a specific player.
    /// </summary>
    private void ReopenBrainRole(EntityUid brain)
    {
        if (TryComp<GhostRoleComponent>(brain, out var ghostRole) && HasComp<GhostTakeoverAvailableComponent>(brain))
        {
            if (!ghostRole.ReregisterOnGhost)
                return;

            ghostRole.Taken = false;
            RegisterGhostRole((brain, ghostRole));
            return;
        }

        if (HasComp<ToggleableGhostRoleComponent>(brain))
            _toggleableGhostRole.StartSearching(brain);
    }

    /// <summary>
    /// Whether the entity is a borg chassis or borg brain, and a mind is in it or in its other half.
    /// </summary>
    private bool IsBorgOccupied(EntityUid uid)
    {
        if (!HasComp<BorgChassisComponent>(uid) && !HasComp<BorgBrainComponent>(uid))
            return false;

        return _mindSystem.TryGetMind(uid, out _, out _)
            || TryGetOtherBorgHalf(uid, out var other) && _mindSystem.TryGetMind(other.Value, out _, out _);
    }

    /// <summary>
    /// Whether a mind is only moving between a chassis, a borg brain or the organic brain inside an MMI.
    /// </summary>
    private bool IsMindMovingWithinBorg(EntityUid from, EntityUid? to)
        => to is { } target && IsBorgMindHolder(from) && IsBorgMindHolder(target);

    private bool IsBorgMindHolder(EntityUid uid)
        => HasComp<BorgChassisComponent>(uid) || HasComp<BorgBrainComponent>(uid) || HasComp<BrainComponent>(uid);

    /// <summary>
    /// Gets the brain installed in a chassis, or the chassis that a brain is installed in.
    /// </summary>
    private bool TryGetOtherBorgHalf(EntityUid uid, [NotNullWhen(true)] out EntityUid? other)
    {
        if (TryComp<BorgChassisComponent>(uid, out var chassis))
        {
            other = chassis.BrainEntity;
            return other != null;
        }

        other = null;
        if (!HasComp<BorgBrainComponent>(uid)
            || !_container.TryGetContainingContainer(uid, out var container)
            || !TryComp<BorgChassisComponent>(container.Owner, out var host)
            || host.BrainEntity != uid)
            return false;

        other = container.Owner;
        return true;
    }
}
