using Content.Shared._Starlight.Mechs.Components;
using Content.Shared.Actions.Components;
using Content.Shared.Silicons.Borgs.Components;

// ReSharper disable CheckNamespace
namespace Content.Client.Actions;

public sealed partial class ActionsSystem
{
    private bool ShouldShowBorgModuleAction(EntityUid user, Entity<ActionComponent> action)
        => !HasComp<MechPilotComponent>(user) || GetEvent(action) is not BorgModuleActionSelectedEvent;

    private static bool IsExternalAction(Entity<ActionComponent> action)
        => action.Comp.Container != null && action.Comp.Container != action.Comp.AttachedEntity;
}
