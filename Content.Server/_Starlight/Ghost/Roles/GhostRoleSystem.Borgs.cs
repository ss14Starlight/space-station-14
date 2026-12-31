using System.Diagnostics.CodeAnalysis;
using Content.Server._Starlight.Ghost.Roles.Components;
using Content.Server.Ghost.Roles.Components;
using Content.Shared.Body.Components;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Silicons.Borgs.Components;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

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

    /// <summary>
    /// The last brain that left a body, which body that was, and when.
    /// </summary>
    private (EntityUid Brain, EntityUid? Body, GameTick Tick) _lastBrainOut;

    private void InitializeBorgs()
    {
        SubscribeLocalEvent<MindContainerComponent, MindAddedMessage>(OnBorgMindAdded);
        // SharedBorgSystem and StationAiSystem already use the more fitting components for this event.
        SubscribeLocalEvent<MetaDataComponent, MindRemovedMessage>(OnBorgMindRemoved);
        SubscribeLocalEvent<MetaDataComponent, MobStateChangedEvent>(OnBorgStateChanged);
        SubscribeLocalEvent<BorgBrainComponent, EntGotInsertedIntoContainerMessage>(OnBorgBrainInserted);
        SubscribeLocalEvent<BrainComponent, EntGotInsertedIntoContainerMessage>(OnOrganicBrainInserted);
        SubscribeLocalEvent<BorgBrainComponent, EntParentChangedMessage>(OnBrainParentChanged);
        SubscribeLocalEvent<BrainComponent, EntParentChangedMessage>(OnBrainParentChanged);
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
        RememberBorgName(ent, args);

        if (!HasComp<BorgChassisComponent>(ent)
            || TerminatingOrDeleted(ent)
            || IsMindMovingWithinBorg(ent, args.TransferEntity)
            || !TryGetOtherBorgHalf(ent, out var brain))
            return;

        // A role on the chassis decides for itself whether to reopen.
        if (HasComp<GhostRoleComponent>(ent) && HasComp<GhostTakeoverAvailableComponent>(ent))
            return;

        if (IsBorgBroken(ent))
        {
            EnsureComp<AbandonedBorgComponent>(ent);
            return;
        }

        ReopenBrainRole(brain.Value);
    }

    /// <summary>
    /// Nobody wants to join a wreck, so the brain's role is put on hold while its borg is broken.
    /// </summary>
    private void OnBorgStateChanged(Entity<MetaDataComponent> ent, ref MobStateChangedEvent args)
    {
        if (!HasComp<BorgChassisComponent>(ent) || !TryGetOtherBorgHalf(ent, out var brain))
            return;

        if (args.NewMobState != MobState.Alive)
            HoldBrainRole(ent, brain.Value);
        else if (RemComp<AbandonedBorgComponent>(ent))
            ReopenBrainRole(brain.Value);
    }

    /// <summary>
    /// A brain that is already offered can be installed in a borg that nobody should be able to join.
    /// </summary>
    private void OnBorgBrainInserted(Entity<BorgBrainComponent> ent, ref EntGotInsertedIntoContainerMessage args)
    {
        if (!TryGetOtherBorgHalf(ent, out var chassis))
            return;

        // A brain that brings its own player along can be put in a borg that someone else left.
        if (_mindSystem.TryGetMind(chassis.Value, out _, out var mind) || _mindSystem.TryGetMind(ent, out _, out mind))
            RenameBorgForNewPlayer(ent, mind.UserId);

        if (IsBorgBroken(chassis.Value))
            HoldBrainRole(chassis.Value, ent);
        else if (IsBorgOccupied(ent) && TryComp<GhostRoleComponent>(ent, out var ghostRole))
            UnregisterGhostRole((ent, ghostRole));
    }

    /// <summary>
    /// An MMI's own ghost role stays closed when its player leaves along with the organic brain, since an empty MMI is
    /// of no use to anyone. Offer it again once it gets a brain without a player.
    /// </summary>
    private void OnOrganicBrainInserted(Entity<BrainComponent> ent, ref EntGotInsertedIntoContainerMessage args)
    {
        var mmi = args.Container.Owner;

        // If the brain had a player, they have already been moved to the MMI.
        if (TryComp<MMIComponent>(mmi, out var mmiComp)
            && args.Container.ID == mmiComp.BrainSlotId
            && !IsBorgOccupied(mmi))
            ReopenBrainRole(mmi);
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
    /// Takes the brain's untaken ghost role off the list until its chassis is repaired or the brain is taken out.
    /// </summary>
    private void HoldBrainRole(EntityUid chassis, EntityUid brain)
    {
        if (!TryComp<GhostRoleComponent>(brain, out var ghostRole)
            || ghostRole.Taken
            || !HasComp<GhostTakeoverAvailableComponent>(brain))
            return;

        UnregisterGhostRole((brain, ghostRole));
        EnsureComp<AbandonedBorgComponent>(chassis);
    }

    /// <summary>
    /// Reopens the ghost role that a borg brain already has, or switches a positronic brain back on.
    /// Does nothing to other brains, since those belong to a specific player.
    /// </summary>
    private void ReopenBrainRole(EntityUid brain)
    {
        if (TryComp<GhostRoleComponent>(brain, out var ghostRole) && HasComp<GhostTakeoverAvailableComponent>(brain))
        {
            if (ghostRole.Taken && !ghostRole.ReregisterOnGhost)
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
            || (TryGetOtherBorgHalf(uid, out var other) && _mindSystem.TryGetMind(other.Value, out _, out _));
    }

    private bool IsBorgBroken(EntityUid chassis)
        => TryComp<MobStateComponent>(chassis, out var mobState) && mobState.CurrentState != MobState.Alive;

    /// <summary>
    /// Whether the entity is the brain of a broken borg. If so, its role is put on hold instead of being listed.
    /// </summary>
    private bool TryHoldBrainRole(EntityUid uid)
    {
        if (!HasComp<BorgBrainComponent>(uid) || !TryGetOtherBorgHalf(uid, out var chassis) || !IsBorgBroken(chassis.Value))
            return false;

        EnsureComp<AbandonedBorgComponent>(chassis.Value);
        return true;
    }

    /// <summary>
    /// A mind follows its brain out of a body right after the brain is moved. The body no longer knows the brain by then,
    /// so remember where it came from.
    /// </summary>
    private void OnBrainParentChanged<T>(Entity<T> ent, ref EntParentChangedMessage args) where T : IComponent
        => _lastBrainOut = (ent, args.OldParent, _timing.CurTick);

    /// <summary>
    /// Whether a mind is only moving between a chassis and its own brain, or between an MMI and its own organic brain.
    /// </summary>
    private bool IsMindMovingWithinBorg(EntityUid from, EntityUid? to)
    {
        if (to is not { } target)
            return false;

        // The brain was just installed.
        if ((TryGetOtherBorgHalf(from, out var other) && other == target)
            || (TryComp<MMIComponent>(target, out var targetMmi) && targetMmi.BrainSlot.Item == from))
            return true;

        // The brain was just taken out.
        return _lastBrainOut == (target, from, _timing.CurTick)
            && (HasComp<BorgChassisComponent>(from) || HasComp<MMIComponent>(from));
    }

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
