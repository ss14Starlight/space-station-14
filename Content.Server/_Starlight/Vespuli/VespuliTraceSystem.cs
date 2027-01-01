using Content.Server.Administration;
using Content.Server.Administration.Systems;
using Content.Server.Actions;
using Content.Shared.Flash;
using Content.Shared.StepTrigger.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Content.Shared._Starlight.Vespuli;
using Content.Shared._Starlight.Scent.Components;
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server.Administration.Logs;
using Content.Shared.Administration;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Eye;
using Content.Shared.Ghost;
using Content.Shared.ActionBlocker;
using Content.Shared.Players.RateLimiting;
using Robust.Server.Player;
using Robust.Shared.Spawners;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using Content.Shared._Starlight.Medical.Body.Systems;

namespace Content.Server._Starlight.Vespuli;

public sealed partial class VespuliTraceSystem : EntitySystem
{
    private static readonly EntProtoId TraceActionPrototype = "ActionSpawnTrace";
    private const float TraceDespawnTime = 1200f;
    private const float TriggeredTraceDespawnTime = 1200f;

    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private QuickDialogSystem _quickDialog = default!;
    [Dependency] private StepTriggerSystem _stepTrigger = default!;
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedInternalsSystem _internals = default!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VespuliTraceActionComponent, MapInitEvent>(OnActionMapInit);
        SubscribeLocalEvent<VespuliTraceActionComponent, ComponentShutdown>(OnActionShutdown);
        SubscribeLocalEvent<VespuliTraceActionComponent, ComponentRemove>(OnVespuliTraceViewerRemove);
        SubscribeLocalEvent<VespuliTraceActionComponent, GetVisMaskEvent>(OnVespuliTraceGetVisMask);
        SubscribeLocalEvent<VespuliTraceComponent, StepTriggerAttemptEvent>(OnVespuliTraceStepAttempt);
        SubscribeLocalEvent<VespuliTraceComponent, StepTriggeredOffEvent>(OnVespuliTraceTriggered);
        SubscribeLocalEvent<VespuliTraceComponent, FlashAttemptEvent>(OnVespuliTraceFlashAttempt);
        SubscribeLocalEvent<VespuliTraceActionEvent>(OnSpawnTrace);
        SubscribeLocalEvent<EraseEvent>(OnTraceOwnerErased);
    }

    private void OnVespuliTraceViewerRemove(EntityUid uid, VespuliTraceActionComponent component, ComponentRemove args) =>
        _eye.RefreshVisibilityMask(uid);

    private void OnVespuliTraceGetVisMask(Entity<VespuliTraceActionComponent> ent, ref GetVisMaskEvent args) =>
        args.VisibilityMask |= (int) VisibilityFlags.VespuliTrace;

    private void OnActionMapInit(EntityUid uid, VespuliTraceActionComponent component, MapInitEvent args)
    {
        _actions.AddAction(uid, ref component.ActionEntity, component.Action);
        _eye.RefreshVisibilityMask(uid);
    }

    private void OnActionShutdown(EntityUid uid, VespuliTraceActionComponent component, ComponentShutdown args)
    {
        if (Deleted(uid) || component.ActionEntity is null)
            return;

        _actions.RemoveAction((uid, null), component.ActionEntity);
    }

    private void OnSpawnTrace(VespuliTraceActionEvent args)
    {
        if (args.Handled
            || !TryComp<VespuliTraceActionComponent>(args.Performer, out var traceAction)
            || !TryComp<ActorComponent>(args.Performer, out var actor))
            return;

        var performer = args.Performer;
        var session = actor.PlayerSession;
        var action = args.Action;
        var useSequence = ++traceAction.UseSequence;
        _quickDialog.OpenDialog(
            session,
            Loc.GetString("vespuli-trace-dialog-title"),
            Loc.GetString("vespuli-trace-dialog-prompt"),
            (string phrase) =>
            {
                if (Deleted(performer) || !_actionBlocker.CanConsciouslyPerformAction(performer))
                    return;

                if (!TryComp<ActorComponent>(performer, out var currentActor))
                    return;

                if (currentActor.PlayerSession != session
                    || currentActor.PlayerSession.AttachedEntity != performer)
                    return;

                if (!TryComp<VespuliTraceActionComponent>(performer, out var component))
                    return;

                phrase = phrase.Trim();
                if (phrase.Length == 0 || IsMuted(performer))
                    return;

                if (_chatManager.MessageCharacterLimit(currentActor.PlayerSession, phrase))
                    return;

                if (_chatManager.HandleRateLimit(currentActor.PlayerSession) != RateLimitStatus.Allowed)
                    return;

                var xform = Transform(performer);
                var trace = Spawn(component.TracePrototype, _transform.GetMapCoordinates(performer, xform: xform));
                var traceComponent = Comp<VespuliTraceComponent>(trace);
                traceComponent.Phrase = phrase;
                traceComponent.OwnerUid = performer;
                traceComponent.OwnerUserId = currentActor.PlayerSession.UserId;
                traceComponent.OwnerName = Name(performer);
                ResetDespawnTimer(trace);
            },
            () =>
            {
                if (Deleted(performer)
                    || !TryComp<VespuliTraceActionComponent>(performer, out var currentTraceAction)
                    || currentTraceAction.UseSequence != useSequence)
                    return;

                _actions.ClearCooldown(action.AsNullable());
            });

        args.Handled = true;
    }

    private void OnVespuliTraceStepAttempt(EntityUid uid, VespuliTraceComponent component, ref StepTriggerAttemptEvent args)
        => args.Continue = true;

    private void OnVespuliTraceTriggered(Entity<VespuliTraceComponent> entity, ref StepTriggeredOffEvent args)
    {
        var uid = entity.Owner;
        var component = entity.Comp;

        var target = args.Tripper;

        var canSmellTrace = TryComp<SmellerComponent>(target, out var smeller)
            && smeller.Sniffing
            && !(smeller.Perception == ScentPerception.Partial
                && _internals.AreInternalsWorking(target));
        if (!HasTraceAction(target) && !canSmellTrace)
            return;

        if (!TryComp<ActorComponent>(target, out var actor))
            return;

        if (component.OwnerUserId == null
            || component.OwnerUid is not { } owner
            || Deleted(owner)
            || IsMutedByOwner(component.OwnerUserId.Value, owner)
            || component.Phrase.Length > _chatManager.MaxMessageLength)
            return;

        var wrappedMessage = _chat.WrapPublicMessage(uid, FormattedMessage.EscapeText(component.OwnerName), FormattedMessage.EscapeText(component.Phrase));
        _chatManager.ChatMessageToOne(
            ChatChannel.Local,
            component.Phrase,
            wrappedMessage,
            uid,
            false,
            actor.PlayerSession.Channel,
            recordReplay: false,
            author: component.OwnerUserId);

        _adminLogger.Add(LogType.Chat, LogImpact.Low,
            $"Say from {component.OwnerName} (Vespuli trace, user {component.OwnerUserId}): {component.Phrase}.");

        ResetDespawnTimer(uid, TriggeredTraceDespawnTime);

        // Play trigger sound
        _audio.PlayEntity(component.TriggerSound, target, uid, AudioParams.Default.WithVolume(1f));
    }

    private void OnTraceOwnerErased(ref EraseEvent args)
    {
        var query = EntityQueryEnumerator<VespuliTraceComponent>();
        while (query.MoveNext(out var uid, out var trace))
        {
            if (trace.OwnerUserId != args.PlayerNetUserId)
                continue;

            trace.OwnerUserId = null;
            _stepTrigger.SetActive(uid, false);
            QueueDel(uid);
        }
    }

    private bool IsMuted(EntityUid uid) =>
        TryComp<AdminFrozenComponent>(uid, out var frozen) && frozen.Muted;

    private bool IsMutedByOwner(NetUserId ownerUserId, EntityUid formerBody)
    {
        if (_playerManager.TryGetSessionById(ownerUserId, out var session)
            && session.AttachedEntity is { } attached)
            return IsMuted(attached);

        if (TryComp<ActorComponent>(formerBody, out var actor)
            && actor.PlayerSession.UserId != ownerUserId)
            return false;

        return IsMuted(formerBody);
    }

    private bool HasTraceAction(EntityUid uid)
    {
        foreach (var action in _actions.GetActions(uid))
        {
            if (MetaData(action.Owner).EntityPrototype?.ID == TraceActionPrototype.Id)
                return true;
        }

        return false;
    }

    private void OnVespuliTraceFlashAttempt(EntityUid uid, VespuliTraceComponent component, ref FlashAttemptEvent args)
    {
        if (args.IsImmunityQuery)
            return;

        args.Cancelled = true;
        QueueDel(uid);
    }

    private void ResetDespawnTimer(EntityUid uid, float lifetime = TraceDespawnTime)
        => EnsureComp<TimedDespawnComponent>(uid).Lifetime = lifetime;
}
