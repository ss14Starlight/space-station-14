using System.Linq;
using Content.Shared.ActionBlocker;
using Content.Shared.Body.Organ;
using Content.Shared.Interaction;
using Content.Shared.Movement.Components;
using Content.Shared._Starlight.Silicons.Borgs;
using Content.Shared._Starlight.Silicons;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared._Starlight.Access;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Utility;

// ReSharper disable CheckNamespace

namespace Content.Shared._Starlight.Computers.RemoteControl;

public abstract partial class SharedRemoteControlConsoleSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    protected SharedUserInterfaceSystem SharedUi => _ui;

    /// <summary>
    /// Gets the remote entity controlled by an actor.
    /// </summary>
    /// <param name="actor">The controlling entity.</param>
    /// <param name="remoteEntity">The remote entity, if the actor controls one.</param>
    /// <returns>True if the actor controls a remote entity.</returns>
    public bool TryGetControlledEntity(EntityUid actor, out EntityUid remoteEntity)
    {
        if (TryComp<RemoteControlControllerComponent>(actor, out var controller))
        {
            foreach (var consoleUid in controller.Consoles)
            {
                if (!TryComp<RemoteControlConsoleComponent>(consoleUid, out var console)
                    || console.Controller != actor
                    || !TryGetRemoteEntity(console, out remoteEntity))
                    continue;

                return true;
            }
        }

        remoteEntity = default;
        return false;
    }

    public virtual bool TryGetControllerForRemoteEntity(EntityUid remoteEntity, out EntityUid controller)
    {
        var query = EntityQueryEnumerator<RemoteControlConsoleComponent>();
        while (query.MoveNext(out var consoleUid, out var console))
        {
            if (console.Controller is not { } activeController
                || !TryGetRemoteEntity((consoleUid, console), out var candidateRemote)
                || candidateRemote != remoteEntity)
                continue;

            controller = activeController;
            return true;
        }

        controller = default;
        return false;
    }

    public EntityUid? GetPredictedAudioUser(EntityUid? user)
    {
        if (user is not { } remoteEntity
            || (!HasComp<RemoteControlInterfaceTargetComponent>(remoteEntity)
                && !HasComp<RemoteControlBrainComponent>(remoteEntity))
            || !TryGetControllerForRemoteEntity(remoteEntity, out var controller))
            return user;

        return controller;
    }

    /// <summary>
    /// Checks whether the controlled remote entity is eligible to perform conscious actions.
    /// </summary>
    /// <remarks>
    /// This checks the remote entity through <c>ConsciousAttemptEvent</c> and does not check whether the controller
    /// can act.
    /// </remarks>
    /// <param name="remoteEntity">The controlled remote entity whose conscious-action eligibility is checked.</param>
    /// <returns>
    /// <see langword="true"/> if the remote entity can perform conscious actions; otherwise, <see langword="false"/>.
    /// </returns>
    public bool CanRemoteControlledEntityAct(EntityUid remoteEntity)
        => _actionBlocker.CanConsciouslyPerformAction(remoteEntity);
    [SubscribeLocalEvent]
    private void OnRemoteControlInteractionCheck(ref RemoteControlInteractionCheckEvent args)
    {
        if (!TryGetControlledEntity(args.Actor, out var remoteEntity))
            return;

        args.RemoteEntity = remoteEntity;
        args.Allowed = CanRemoteControlledEntityAct(remoteEntity)
            && _interaction.InRangeAndAccessible(remoteEntity, args.Target);
    }

    [SubscribeLocalEvent]
    private void OnBorgAccessRead(EntityUid uid, BorgChassisComponent component, ref AccessReadEvent args)
    {
        if (TryGetControllerForRemoteEntity(uid, out var controller) && controller != uid)
            args.AccessSource = controller;
    }

    [SubscribeLocalEvent]
    private void OnRemoteUiInteractionActor(ref RemoteControlUiInteractionActorEvent args)
    {
        var stationAi = HasComp<StationAiHeldComponent>(args.Controller);
        if (stationAi
            && (!args.UiKey.Equals(BorgUiKey.Key)
                || args.Message is not OpenBoundInterfaceMessage
                    and not BorgSetNameBuiMessage
                    and not BorgToggleLockdownBuiMessage
                    and not CloseBoundInterfaceMessage
                || !CanStationAiUseBorgUi(args.Controller, args.Target)))
            return;

        if (stationAi && IsStationAiInCore(args.Controller))
        {
            args.Actor = args.Target;
            return;
        }

        if (!TryGetControlledEntity(args.Controller, out var remoteEntity)
            || !CanRemoteControlledEntityAct(remoteEntity))
            return;

        if (stationAi && remoteEntity != args.Target)
            return;

        if (!args.IsOpenAttempt
            && args.Target != remoteEntity
            && !_ui.IsUiOpen(args.Target, args.UiKey, remoteEntity))
            return;

        if (!_interaction.IsAccessible(remoteEntity, args.Target))
            return;

        args.Actor = remoteEntity;
    }

    [SubscribeLocalEvent]
    private void OnGetStationAiVerbs(GetVerbsEvent<AlternativeVerb> args) => AddStationAiRemoteControlVerb(args);

    [SubscribeLocalEvent(after: [typeof(ActivatableUISystem)])]
    private void OnGetStationAiBorgInterfaceActivationVerb(GetVerbsEvent<ActivationVerb> args)
    {
        if (!TryComp<ActivatableUIComponent>(args.Target, out var activatableUi)
            || activatableUi.Key?.Equals(BorgUiKey.Key) != true
            || !TryComp<BorgChassisComponent>(args.Target, out var chassis)
            || chassis.BrainEntity is not { } brain
            || !TryComp<RemoteControlBrainComponent>(brain, out var remoteBrain)
            || !remoteBrain.StationAiOnly
            || !HasComp<StationAIShuntComponent>(brain)
            || !TryGetStationAiBorgUiActor(args.User, args.Target, brain, out var actor)
            || !CanStationAiUseBorgUi(actor, args.Target)
            || !_ui.HasUi(args.Target, BorgUiKey.Key))
            return;

        var text = Loc.GetString(activatableUi.VerbText);
        args.Verbs.RemoveWhere(verb => verb.Text == text);

        var target = args.Target;
        args.Verbs.Add(new ActivationVerb
        {
            Text = text,
            Icon = new SpriteSpecifier.Texture(new("/Textures/Interface/VerbIcons/settings.svg.192dpi.png")),
            Act = () => _ui.OpenUi(target, BorgUiKey.Key, actor)
        });
    }

    private void AddStationAiRemoteControlVerb(GetVerbsEvent<AlternativeVerb> args)
    {
        if (!TryGetStationAiForRemoteControlVerb(args.User, out var controller)
            || !IsRemoteControlTarget(args.Target)
            || !_actionBlocker.CanConsciouslyPerformAction(controller))
            return;

        var target = args.Target;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("action-ai-remote-control"),
            Icon = new SpriteSpecifier.Texture(new("/Textures/Interface/VerbIcons/vv.svg.192dpi.png")),
            Act = () =>
            {
                var remoteControl = new AIRemoteControlActionEvent
                {
                    Target = target,
                    Performer = controller
                };
                RaiseLocalEvent(controller, remoteControl);
            }
        });
    }

    protected bool CanStationAiUseBorgUi(EntityUid controller, EntityUid target)
    {
        if (!TryComp<BorgChassisComponent>(target, out var chassis)
            || chassis.BrainEntity is not { } brain
            || !TryComp<RemoteControlBrainComponent>(brain, out var remoteBrain)
            || !remoteBrain.StationAiOnly
            || !HasComp<StationAIShuntComponent>(brain))
            return false;

        if (IsRemoteControlledByStationAi(controller, target, brain))
            return true;

        return IsStationAiInCore(controller) || controller == target && IsStationAiShuntedInto(target);
    }

    protected bool IsStationAiInCore(EntityUid entity)
        => HasComp<StationAiHeldComponent>(entity)
            && TryComp<StationAIShuntableComponent>(entity, out var shuntable)
            && shuntable.Inhabited == null;

    private bool TryGetStationAiBorgUiActor(EntityUid user, EntityUid target, EntityUid brain, out EntityUid actor)
    {
        if (IsStationAiInCore(user))
        {
            actor = user;
            return true;
        }

        if (TryGetControllerForRemoteEntity(user, out var controller)
            && HasComp<StationAiHeldComponent>(controller)
            && IsRemoteControlledByStationAi(controller, target, brain))
        {
            actor = controller;
            return true;
        }

        if (user == target && IsStationAiShuntedInto(target))
        {
            actor = user;
            return true;
        }

        actor = default;
        return false;
    }

    private bool TryGetStationAiForRemoteControlVerb(EntityUid user, out EntityUid controller)
    {
        if (IsStationAiInCore(user))
        {
            controller = user;
            return true;
        }

        if (TryGetControllerForRemoteEntity(user, out controller) && IsStationAiInCore(controller))
            return true;

        controller = default;
        return false;
    }

    private bool IsRemoteControlTarget(EntityUid target)
    {
        if (TryComp<RemoteControlInterfaceTargetComponent>(target, out var interfaceTarget))
        {
            return interfaceTarget.RemoteBrain is { } brain
                && HasComp<RemoteControlBrainComponent>(brain);
        }

        return HasComp<RemoteControlBrainComponent>(target);
    }

    private bool IsStationAiShuntedInto(EntityUid target)
    {
        if (!TryComp<StationAIShuntComponent>(target, out var shunt)
            || shunt.Return is not { } returnTarget
            || !TryComp<StationAIShuntableComponent>(returnTarget, out var shuntable))
            return false;

        return shuntable.Inhabited == target;
    }

    private bool IsRemoteControlledByStationAi(EntityUid controller, EntityUid target, EntityUid brain)
    {
        if (!HasComp<StationAiHeldComponent>(controller)
            || !TryComp<RemoteControlControllerComponent>(controller, out var controllerComp))
            return false;

        foreach (var consoleUid in controllerComp.Consoles)
        {
            if (!TryComp<RemoteControlConsoleComponent>(consoleUid, out var console)
                || console.Controller != controller
                || console.RemoteBrain != brain
                || !TryComp<RemoteControlBrainComponent>(brain, out var remoteBrain)
                || !remoteBrain.StationAiOnly
                || !TryGetRemoteEntity((consoleUid, console), out var remoteEntity)
                || remoteEntity != target)
                continue;

            return true;
        }

        return false;
    }

    public bool TryGetRemoteEntity(Entity<RemoteControlConsoleComponent?> entity, out EntityUid remoteEntity)
    {
        if (Resolve(entity, ref entity.Comp)) return TryGetRemoteEntity(entity.Comp, out remoteEntity);
        remoteEntity = default;
        return false;
    }

    private bool TryGetRemoteEntity(RemoteControlConsoleComponent component, out EntityUid remoteEntity)
    {
        remoteEntity = default;
        if (component.RemoteBrain is not { } brain)
            return false;

        if (TryGetBody(component, out var body))
        {
            remoteEntity = body;
            return true;
        }

        remoteEntity = brain;
        return true;
    }

    public bool TryGetBody(Entity<RemoteControlConsoleComponent?> entity, out EntityUid body)
    {
        if (Resolve(entity, ref entity.Comp)) return TryGetBody(entity.Comp, out body);
        body = default;
        return false;
    }

    private bool TryGetBody(RemoteControlConsoleComponent component, out EntityUid body)
    {
        body = default;
        if (component.RemoteBrain is not { } brain)
            return false;

        if (TryComp<OrganComponent>(brain, out var organ)
            && organ.Body is { } organBody
            && TryComp<RemoteControlInterfaceTargetComponent>(organBody, out var organTarget)
            && organTarget.RemoteBrain == brain)
        {
            body = organBody;
            return true;
        }

        if (_containers.TryGetContainingContainer(brain, out var container)
            && TryComp<RemoteControlInterfaceTargetComponent>(container.Owner, out var interfaceTarget)
            && interfaceTarget.RemoteBrain == brain
            && (body = container.Owner) != default)
            return true;

        if (!HasComp<InputMoverComponent>(brain))
            return false;

        body = brain;
        return true;
    }
}
