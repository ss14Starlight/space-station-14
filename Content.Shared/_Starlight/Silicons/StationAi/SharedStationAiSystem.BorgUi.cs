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

    [SubscribeLocalEvent(after: [typeof(ActivatableUISystem)])]
    private void OnGetStationAiBorgInterfaceActivationVerb(GetVerbsEvent<ActivationVerb> args)
    {
        if (!IsStationAiInCore(args.User)
            && (args.User != args.Target || !IsStationAiShuntedInto(args.Target)))
            return;

        AddBorgInterfaceActivationVerb(args, args.User);
    }

    public bool CanUseBorgInterface(EntityUid user, EntityUid target)
    {
        if (!HasComp<BorgChassisComponent>(target))
            return false;

        return (user == target && IsStationAiShuntedInto(target))
            || (IsStationAiInCore(user) && _borgUiInteraction.InRangeAndAccessible(user, target));
    }

    public bool IsStationAiInCore(EntityUid entity)
        => HasComp<StationAiHeldComponent>(entity)
            && TryComp<StationAIShuntableComponent>(entity, out var shuntable)
            && shuntable.Inhabited == null;

    public bool IsStationAiShuntedInto(EntityUid target)
    {
        if (!TryComp<StationAIShuntComponent>(target, out var shunt)
            || shunt.Return is not { } returnTarget
            || !TryComp<StationAIShuntableComponent>(returnTarget, out var shuntable))
            return false;

        return shuntable.Inhabited == target;
    }

    public bool IsBorgInterfaceMessageAllowed(BoundUserInterfaceMessage? message)
        => message is OpenBoundInterfaceMessage
            or CloseBoundInterfaceMessage
            or BorgSetNameBuiMessage
            or BorgToggleLockdownBuiMessage;

    public bool CanStationAiToggleBorgLockdown(EntityUid borg)
        => !HasComp<BorgLockdownComponent>(borg)
            && !_borgUiEmag.CheckFlag(borg, EmagType.Interaction);

    public void AddBorgInterfaceActivationVerb(GetVerbsEvent<ActivationVerb> args, EntityUid actor)
    {
        if (!TryComp<ActivatableUIComponent>(args.Target, out var activatableUi)
            || activatableUi.Key?.Equals(BorgUiKey.Key) != true
            || !HasComp<BorgChassisComponent>(args.Target)
            || !CanUseBorgInterface(actor, args.Target)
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
