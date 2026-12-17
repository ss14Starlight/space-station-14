using Content.Shared.Interaction;
using Content.Shared.Emag.Systems;
using Content.Shared.Silicons.Borgs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Content.Shared._Starlight.Silicons.Borgs;
using Robust.Shared.Utility;

// ReSharper disable CheckNamespace

namespace Content.Shared.Silicons.StationAi;

public abstract partial class SharedStationAiSystem
{
    [Dependency] private SharedInteractionSystem _borgUiInteraction = default!;
    [Dependency] private EmagSystem _borgUiEmag = default!;

    [SubscribeLocalEvent]
    private void OnBorgInterfaceCheckRange(
        Entity<BorgChassisComponent> borg,
        ref BoundUserInterfaceCheckRangeEvent args)
    {
        if (!args.UiKey.Equals(BorgUiKey.Key)
            || (!HasComp<StationAiHeldComponent>(args.Actor.Owner)
                && (args.Actor.Owner != borg.Owner || !IsStationAiShuntedInto((borg.Owner, null)))))
            return;

        args.Result = CanUseBorgInterface((args.Actor.Owner, null), (borg.Owner, null))
            ? BoundUserInterfaceRangeResult.Pass
            : BoundUserInterfaceRangeResult.Fail;
    }

    [SubscribeLocalEvent(after: [typeof(ActivatableUISystem)])]
    private void OnGetStationAiBorgInterfaceActivationVerb(GetVerbsEvent<ActivationVerb> args)
    {
        if (!IsStationAiInCore((args.User, null))
            && (args.User != args.Target || !IsStationAiShuntedInto((args.Target, null))))
            return;

        AddBorgInterfaceActivationVerb(args, args.User);
    }

    /// <summary>
    /// Determines whether a Station AI actor may access a borg's interface.
    /// </summary>
    /// <param name="user">The AI's shuntable mind entity, or the borg entity when the AI is shunted.</param>
    /// <param name="target">The borg chassis whose interface is being accessed.</param>
    /// <returns>
    /// True if the AI is shunted into the target borg, or is held in its core and can access the target through its
    /// camera on an accessible grid; false if required components are missing or the target is inaccessible.
    /// </returns>
    public bool CanUseBorgInterface(
        Entity<StationAIShuntableComponent?> user,
        Entity<BorgChassisComponent?> target)
    {
        var hasShuntable = Resolve(user, ref user.Comp, false);
        if (!Resolve(target, ref target.Comp, false) || target.Comp is null)
            return false;

        if (user.Owner == target.Owner && IsStationAiShuntedInto((target.Owner, null)))
            return true;

        return hasShuntable
            && user.Comp is not null
            && IsStationAiInCore(user)
            && _borgUiInteraction.InRangeAndAccessible(user.Owner, target.Owner);
    }

    /// <summary>
    /// Checks whether a Station AI is held in its core and is not inhabiting another body.
    /// </summary>
    /// <param name="entity">The entity that must contain a Station AI shuntable component.</param>
    /// <returns>True when the shuntable entity is held by a core with no active shunt; false otherwise.</returns>
    public bool IsStationAiInCore(Entity<StationAIShuntableComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp, false) || entity.Comp is null)
            return false;

        return HasComp<StationAiHeldComponent>(entity.Owner) && entity.Comp.Inhabited is null;
    }

    /// <summary>
    /// Checks whether a borg is currently inhabited by a Station AI that can return to its core.
    /// </summary>
    /// <param name="target">The entity that must have a Station AI shunt component.</param>
    /// <returns>
    /// True when the target's return AI has a shuntable component whose inhabited entity is the target; false
    /// when either required component or the matching shunt relationship is absent.
    /// </returns>
    public bool IsStationAiShuntedInto(Entity<StationAIShuntComponent?> target)
    {
        if (!Resolve(target, ref target.Comp, false)
            || target.Comp is null
            || target.Comp.Return is not { } returnTarget
            || !TryComp<StationAIShuntableComponent>(returnTarget, out var shuntable))
            return false;

        return shuntable.Inhabited == target.Owner;
    }

    /// <summary>
    /// Checks whether a message is among the limited Borg UI messages available to a Station AI.
    /// </summary>
    /// <param name="message">The message submitted to the Borg UI.</param>
    /// <returns>
    /// True for opening or closing the UI, renaming the borg, or requesting lockdown; false for other or null messages.
    /// </returns>
    public bool IsBorgInterfaceMessageAllowed(BoundUserInterfaceMessage? message)
        => message is OpenBoundInterfaceMessage
            or CloseBoundInterfaceMessage
            or BorgSetNameBuiMessage
            or BorgToggleLockdownBuiMessage;

    /// <summary>
    /// Determines whether a Station AI may engage lockdown on a borg.
    /// </summary>
    /// <param name="borg">The borg chassis to lock down.</param>
    /// <returns>
    /// True only when the chassis exists, is not already locked down, and is not protected by an interaction emag;
    /// this allows engaging lockdown but never releasing it.
    /// </returns>
    public bool CanStationAiToggleBorgLockdown(Entity<BorgChassisComponent?> borg)
    {
        if (!Resolve(borg, ref borg.Comp, false) || borg.Comp is null)
            return false;

        return !HasComp<BorgLockdownComponent>(borg.Owner)
            && !_borgUiEmag.CheckFlag(borg.Owner, EmagType.Interaction);
    }

    /// <summary>
    /// Adds the existing Borg UI activation verb when the Station AI actor may access that borg.
    /// </summary>
    /// <param name="args">The activation verbs being built for a target.</param>
    /// <param name="actor">
    /// The Station AI entity used for a core-bound interface, or the inhabited borg when the AI is shunted into it.
    /// </param>
    public void AddBorgInterfaceActivationVerb(GetVerbsEvent<ActivationVerb> args, EntityUid actor)
    {
        if (!TryComp<ActivatableUIComponent>(args.Target, out var activatableUi)
            || activatableUi.Key?.Equals(BorgUiKey.Key) != true
            || !HasComp<BorgChassisComponent>(args.Target)
            || !CanUseBorgInterface((actor, null), (args.Target, null))
            || !_uiSystem.HasUi(args.Target, BorgUiKey.Key))
            return;

        var text = Loc.GetString(activatableUi.VerbText);
        args.Verbs.RemoveWhere(verb => verb.Text == text);

        var target = args.Target;
        args.Verbs.Add(new ActivationVerb
        {
            Text = text,
            Icon = new SpriteSpecifier.Texture(new("/Textures/Interface/VerbIcons/settings.svg.192dpi.png")),
            Act = () => _uiSystem.OpenUi(target, BorgUiKey.Key, actor)
        });
    }
}
