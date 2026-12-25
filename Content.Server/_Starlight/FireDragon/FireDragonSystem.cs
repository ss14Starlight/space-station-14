using System.Numerics;
using Content.Server.NPC.Components;
using Content.Server.Speech.EntitySystems;
using Content.Server.Speech.Muting;
using Content.Shared._Starlight.FireDragon;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Chat;
using Content.Shared.Interaction;
using Content.Shared.Movement.Components;
using Content.Shared.NPC;
using Content.Shared.Physics;
using Content.Shared.StatusEffectNew;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;

namespace Content.Server._Starlight.FireDragon;

/// <summary>
/// Grants the dragon's actions and uses the HTN melee target for autonomous attacks.
/// </summary>
public sealed partial class FireDragonSystem : SharedFireDragonSystem
{
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedGunSystem _guns = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<FireDragonAbilitiesComponent, NPCMeleeCombatComponent, ActiveNPCComponent>();
        while (query.MoveNext(out var uid, out var dragon, out var combat, out _))
        {
            var ent = new Entity<FireDragonAbilitiesComponent>(uid, dragon);
            if (!TryStartNpcDecision(ent, combat.Target, out var direction))
                continue;

            var distance = direction.Length();

            if (TryNpcDash(ent, direction, distance))
                continue;

            var attack = SelectNpcAttack(ent, distance);
            if (!TryPerformAbility(uid, attack, combat.Target))
                TryNpcRoar(ent, combat.Target, distance);
        }
    }

    /// <summary>
    /// Only a complete dragon can own the shared action references.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnInit(Entity<FireDragonAbilitiesComponent> ent, ref MapInitEvent args)
    {
        if (!TryComp<FireDragonComponent>(ent, out var state))
            return;

        Actions.AddAction(ent, ref state.AncientFlameActionEntity, ent.Comp.AncientFlameAction);
        Actions.AddAction(ent, ref state.TailSlamActionEntity, ent.Comp.TailSlamAction);
        Actions.AddAction(ent, ref state.RoarActionEntity, state.RoarAction);

        if (HasComp<FireDragonDashComponent>(ent))
            Actions.AddAction(ent, ref state.WingDashActionEntity, ent.Comp.WingDashAction);

        Actions.AddAction(ent, ref state.FirebreathActionEntity, ent.Comp.FirebreathAction);
        Dirty(ent, state);
    }

    /// <summary>
    /// Revoke the granted actions if abilities are removed from a living dragon.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnShutdown(Entity<FireDragonAbilitiesComponent> ent, ref ComponentShutdown args)
    {
        if (!TryComp<FireDragonComponent>(ent, out var state))
            return;

        Actions.RemoveAction(state.AncientFlameActionEntity);
        Actions.RemoveAction(state.TailSlamActionEntity);
        Actions.RemoveAction(state.RoarActionEntity);
        Actions.RemoveAction(state.WingDashActionEntity);
        Actions.RemoveAction(state.FirebreathActionEntity);
    }

    /// <summary>
    /// Launch a fireball with the shooter's allegiance captured before it can collide.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnAncientFlame(Entity<FireDragonAbilitiesComponent> ent, ref FireDragonAncientFlameEvent args)
    {
        if (!CanUseServerAbility(ent, args))
            return;

        var origin = TransformSystem.GetMapCoordinates(ent);
        var target = TransformSystem.ToMapCoordinates(args.Target);
        if (target.MapId != origin.MapId
            || Vector2.Distance(origin.Position, target.Position) > ent.Comp.AbilityRange)
            return;

        var direction = target.Position - origin.Position;
        if (direction.LengthSquared() < 0.01f)
            return;

        var projectile = Spawn(ent.Comp.Projectile, origin);
        Factions.Up(ent, projectile);
        _guns.ShootProjectile(projectile, direction, Vector2.Zero, ent, ent, ent.Comp.ProjectileSpeed);
        FinishServerAbility(ent, args);
    }

    /// <summary>
    /// Propagate short-lived fire outwards from the dragon's tile.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnTailSlam(Entity<FireDragonAbilitiesComponent> ent, ref FireDragonTailSlamEvent args)
    {
        if (!CanUseServerAbility(ent, args) || !TryStartWave(ent, out var wave))
            return;

        wave.Rings = true;
        // Two rings cover a maximum 5x5 footprint, excluding the dragon's tile.
        wave.Length = Math.Clamp(ent.Comp.SlamRadius, 1, 2);
        wave.Interval = ent.Comp.SlamRingInterval;
        wave.GroundFireLifetimeOverride = ent.Comp.SlamFireLifetime;
        FinishServerAbility(ent, args);
    }

    /// <summary>
    /// Fix the breath lane to the grid so it moves and rotates with the dungeon.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnFirebreath(Entity<FireDragonAbilitiesComponent> ent, ref FireDragonFirebreathEvent args)
    {
        if (!CanUseServerAbility(ent, args))
            return;

        var origin = TransformSystem.GetMapCoordinates(ent);
        var target = TransformSystem.ToMapCoordinates(args.Target);
        if (origin.MapId != target.MapId
            || Vector2.Distance(origin.Position, target.Position) > ent.Comp.AbilityRange
            || !Occluder.InRangeUnoccluded(origin, target, 0f, ignoreTouching: true))
            return;

        var xform = Transform(ent);
        if (xform.GridUid is not { } gridUid)
            return;

        var inverseRotation = new Angle(-TransformSystem.GetWorldRotation(gridUid).Theta);
        var localDirection = inverseRotation.RotateVec(target.Position - origin.Position);
        if (localDirection.LengthSquared() < 0.01f || !TryStartWave(ent, out var wave))
            return;

        wave.Forward = Vector2.Normalize(localDirection);
        wave.BreathOrigin = TransformSystem.ToCoordinates(gridUid, origin).Position;
        wave.Width = ent.Comp.BreathWidth;
        wave.Length = ent.Comp.BreathLength;
        wave.Interval = ent.Comp.BreathRowInterval;
        FinishServerAbility(ent, args);
    }

    /// <summary>
    /// Use the same validated request as the action button after muting checks.
    /// </summary>
    [SubscribeLocalEvent(before: [typeof(VocalSystem)], after: [typeof(MutingSystem)])]
    private void OnRoarEmote(Entity<FireDragonAbilitiesComponent> ent, ref EmoteEvent args)
    {
        if (args.Handled || args.Emote.ID != ent.Comp.RoarEmote
            || !TryComp<FireDragonComponent>(ent, out var state))
            return;

        args.Handled = TryPerformAbility(ent, state.RoarActionEntity);
        // Actions excludes the predicting player, but a chat emote only runs on the server.
        if (args.Handled && TryComp<ActorComponent>(ent, out var actor)
            && Actions.GetAction(state.RoarActionEntity) is { } roar)
            _audio.PlayEntity(roar.Comp.Sound, actor.PlayerSession, ent);
    }

    /// <summary>
    /// Sample visible prey even during ability recovery, so movement can adapt between attacks.
    /// </summary>
    private bool TryStartNpcDecision(Entity<FireDragonAbilitiesComponent> ent, EntityUid target, out Vector2 direction)
    {
        direction = default;
        var npc = ent.Comp;
        if (Timing.CurTime < npc.NextNpcAction)
            return false;

        var elapsed = Timing.CurTime - npc.NextNpcAction + npc.NpcDecisionInterval;
        npc.NextNpcAction = Timing.CurTime + npc.NpcDecisionInterval;
        npc.Cutoff = null;
        if (!IsEnemyTarget(ent, target))
        {
            npc.TrackedTarget = null;
            return false;
        }

        var origin = TransformSystem.GetMapCoordinates(ent);
        var targetPosition = TransformSystem.GetMapCoordinates(target);
        if (origin.MapId != targetPosition.MapId
            || !Occluder.InRangeUnoccluded(origin, targetPosition, 0f, ignoreTouching: true))
        {
            npc.TrackedTarget = null;
            return false;
        }

        TrackPrey(ent, target, origin, targetPosition, elapsed);
        direction = targetPosition.Position - origin.Position;
        return TryComp<FireDragonComponent>(ent, out var state) && IsReadyForAbility((ent.Owner, state));
    }

    /// <summary>
    /// The HTN target can die, change faction or be queued for deletion between decisions.
    /// </summary>
    private bool IsEnemyTarget(EntityUid source, EntityUid target) =>
        !TerminatingOrDeleted(target) && !EntityManager.IsQueuedForDeletion(target)
        && MobState.IsAlive(target) && !Factions.IsEntityFriendly(source, target);

    /// <summary>
    /// Prefer the slam within its footprint and save the projectile for distant prey.
    /// </summary>
    private EntityUid? SelectNpcAttack(Entity<FireDragonAbilitiesComponent> ent, float distance)
    {
        var state = Comp<FireDragonComponent>(ent);
        if (distance <= Math.Clamp(ent.Comp.SlamRadius, 1, 2))
            return state.TailSlamActionEntity;

        if (distance <= ent.Comp.NpcBreathRange)
            return state.FirebreathActionEntity;

        if (distance <= ent.Comp.AbilityRange)
            return state.AncientFlameActionEntity;

        return null;
    }

    /// <summary>
    /// Save Roar for targets that can be slowed and are not already marked.
    /// </summary>
    private bool TryNpcRoar(Entity<FireDragonAbilitiesComponent> ent, EntityUid target, float distance) =>
        TryComp<FireDragonComponent>(ent, out var state)
        && distance <= state.RoarRange
        && HasComp<MovementSpeedModifierComponent>(target)
        && !_statusEffects.HasEffectComp<PredatorHuntStatusEffectComponent>(target)
        && TryPerformAbility(ent, state.RoarActionEntity);

    /// <summary>
    /// Close a clear gap before spending recovery on a ranged attack. A window
    /// can leave the target visible while blocking the dragon's flight.
    /// </summary>
    private bool TryNpcDash(Entity<FireDragonAbilitiesComponent> ent, Vector2 direction, float distance)
    {
        if (distance <= 0f || distance < ent.Comp.NpcDashMinRange || distance > ent.Comp.AbilityRange
            || !TryComp<FireDragonDashComponent>(ent, out var dash)
            || !TryComp<FireDragonComponent>(ent, out var state)
            || Actions.GetAction(state.WingDashActionEntity) is not { } action
            || !action.Comp.Enabled || Actions.IsCooldownActive(action.Comp) || !Blocker.CanMove(ent))
            return false;

        var origin = TransformSystem.GetMapCoordinates(ent);
        var travel = dash.Speed * (float) dash.Duration.TotalSeconds;
        if (ent.Comp.Cutoff is { } cutoff)
        {
            var lead = TransformSystem.ToMapCoordinates(cutoff).Position - origin.Position;
            if (lead.LengthSquared() >= travel * travel)
                direction = lead;
        }

        var landing = origin.Offset(direction.Normalized() * travel);
        if (!_interaction.InRangeUnobstructed(origin, landing, 0f, CollisionGroup.FlyingMobMask))
            return false;

        TransformSystem.SetWorldRotation(ent, direction.ToWorldAngle());
        return TryPerformAbility(ent, action.Owner);
    }

    /// <summary>
    /// Use the request path for ownership, cooldown, round-end and target validation.
    /// A valid request can still be declined by an ability handler.
    /// </summary>
    private bool TryPerformAbility(EntityUid uid, EntityUid? actionUid, EntityUid? target = null)
    {
        if (Actions.GetAction(actionUid) is not { } action)
            return false;

        var accepted = HasComp<WorldTargetActionComponent>(action)
            ? target is { } prey && !TerminatingOrDeleted(prey)
                && Actions.TryPerformAction(uid, action, null, GetNetCoordinates(Transform(prey).Coordinates))
            : Actions.TryPerformAction(uid, action);
        return accepted && Actions.IsCooldownActive(action.Comp);
    }

    private bool CanUseServerAbility(Entity<FireDragonAbilitiesComponent> ent, BaseActionEvent args) =>
        TryComp<FireDragonComponent>(ent, out var state) && CanUse((ent.Owner, state), args);

    /// <summary>
    /// Projectile and wave attacks only play their sound after the server successfully starts them.
    /// </summary>
    private void FinishServerAbility(Entity<FireDragonAbilitiesComponent> ent, BaseActionEvent args)
    {
        FinishAbility((ent.Owner, Comp<FireDragonComponent>(ent)), args);
        _audio.PlayPvs(ent.Comp.AbilitySound, ent);
    }

    /// <summary>
    /// Snapshot the source factions and grid so the wave can outlive its caster.
    /// </summary>
    private bool TryStartWave(Entity<FireDragonAbilitiesComponent> ent, out DragonFireWaveComponent wave)
    {
        wave = default!;
        var xform = Transform(ent);
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return false;

        var tile = _map.CoordinatesToTile(gridUid, grid, xform.Coordinates);
        var uid = SpawnAttachedTo(null, _map.GridTileToLocal(gridUid, grid, tile));
        Factions.Up(ent, uid);
        wave = AddComp<DragonFireWaveComponent>(uid);
        wave.Source = ent;
        wave.Grid = gridUid;
        wave.Origin = tile;
        wave.GroundFirePrototype = ent.Comp.GroundFirePrototype;
        wave.BreathStepDistance = ent.Comp.BreathStepDistance;
        wave.Distance = ent.Comp.BreathStepDistance;
        wave.NextStep = Timing.CurTime + ent.Comp.WaveStartDelay;

        return true;
    }
}
