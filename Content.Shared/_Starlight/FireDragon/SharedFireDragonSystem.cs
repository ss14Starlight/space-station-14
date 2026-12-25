using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.NPC.Systems;
using Robust.Shared.Network;
using Robust.Shared.Physics.Components;
using Robust.Shared.Timing;

namespace Content.Shared._Starlight.FireDragon;

/// <summary>
/// Predicts Roar, Wing Dash and the recovery shared by all dragon actions.
/// </summary>
public abstract partial class SharedFireDragonSystem : EntitySystem
{
    [Dependency] protected SharedActionsSystem Actions = default!;
    [Dependency] protected SharedTransformSystem TransformSystem = default!;
    [Dependency] protected MobStateSystem MobState = default!;
    [Dependency] protected ActionBlockerSystem Blocker = default!;
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] protected OccluderSystem Occluder = default!;
    [Dependency] protected NpcFactionSystem Factions = default!;
    [Dependency] private MovementModStatusSystem _movementStatus = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private INetManager _net = default!;

    /// <summary>
    /// Predict the action and its cooldown locally. Only the server marks other mobs.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnRoar(Entity<FireDragonComponent> ent, ref FireDragonRoarEvent args)
    {
        if (args.Action.Owner != ent.Comp.RoarActionEntity || !CanUse(ent, args))
            return;

        FinishAbility(ent, args);
        if (!_net.IsServer)
            return;

        var origin = TransformSystem.GetMapCoordinates(ent);
        foreach (var target in _lookup.GetEntitiesInRange(origin, ent.Comp.RoarRange, LookupFlags.Uncontained))
        {
            if (target == ent.Owner || EntityManager.IsQueuedForDeletion(target)
                || !HasComp<MovementSpeedModifierComponent>(target)
                || !MobState.IsAlive(target)
                || Factions.IsEntityFriendly(ent.Owner, target)
                || !Occluder.InRangeUnoccluded(origin, TransformSystem.GetMapCoordinates(target), 0f, ignoreTouching: true))
                continue;

            _movementStatus.TryUpdateMovementSpeedModDuration(target, ent.Comp.HuntEffect,
                ent.Comp.RoarDuration, ent.Comp.RoarSpeedModifier);
        }
    }

    /// <summary>
    /// Keep the optional dash state on the dragon so prediction can rewind a rejected start.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnWingDash(Entity<FireDragonComponent> ent, ref FireDragonWingDashEvent args)
    {
        if (args.Action.Owner != ent.Comp.WingDashActionEntity
            || !CanUse(ent, args)
            || !Blocker.CanMove(ent)
            || !TryComp<FireDragonDashComponent>(ent, out var dash)
            || !TryComp<PhysicsComponent>(ent, out var body)
            || !body.CanCollide)
            return;

        dash.Direction = TransformSystem.GetWorldRotation(ent).ToWorldVec();
        dash.EndTime = Timing.CurTime + dash.Duration;
        Dirty(ent, dash);
        Blocker.UpdateCanMove(ent);
        FinishAbility(ent, args);
    }

    /// <summary>
    /// Check the individual cooldown even for actions raised directly by other systems.
    /// </summary>
    protected bool CanUse(Entity<FireDragonComponent> ent, BaseActionEvent args) =>
        !args.Handled
        && args.Performer == ent.Owner
        && args.Action.Comp.Enabled
        && !Actions.IsCooldownActive(args.Action.Comp)
        && IsReadyForAbility(ent);

    /// <summary>
    /// NPC decisions and player requests share the same recovery and attack restrictions.
    /// </summary>
    protected bool IsReadyForAbility(Entity<FireDragonComponent> ent) =>
        Timing.CurTime >= ent.Comp.NextAbility
        && MobState.IsAlive(ent)
        && Blocker.CanAttack(ent)
        && !(TryComp<FireDragonDashComponent>(ent, out var dash) && dash.Active);

    /// <summary>
    /// Start recovery on the other actions without shortening any longer cooldown.
    /// </summary>
    protected void FinishAbility(Entity<FireDragonComponent> ent, BaseActionEvent args)
    {
        args.Handled = true;
        var recovery = ent.Comp.AbilityRecovery;
        var usedAction = args.Action.Owner;
        ent.Comp.NextAbility = Timing.CurTime + recovery;
        Dirty(ent);

        SetRecoveryCooldown(ent.Comp.AncientFlameActionEntity, usedAction, recovery);
        SetRecoveryCooldown(ent.Comp.TailSlamActionEntity, usedAction, recovery);
        SetRecoveryCooldown(ent.Comp.RoarActionEntity, usedAction, recovery);
        SetRecoveryCooldown(ent.Comp.WingDashActionEntity, usedAction, recovery);
        SetRecoveryCooldown(ent.Comp.FirebreathActionEntity, usedAction, recovery);
    }

    /// <summary>
    /// Actions starts the used action's full cooldown after its event returns.
    /// </summary>
    private void SetRecoveryCooldown(EntityUid? actionUid, EntityUid usedAction, TimeSpan recovery)
    {
        if (actionUid is { } uid && uid != usedAction)
            Actions.SetIfBiggerCooldown(uid, recovery);
    }
}
