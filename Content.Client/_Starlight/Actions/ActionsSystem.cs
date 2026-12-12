using Content.Shared.Actions.Components;
using Content.Shared.Mech.Components;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Vehicle.Components;

// ReSharper disable CheckNamespace
namespace Content.Client.Actions;

public sealed partial class ActionsSystem
{
    private bool ShouldShowMechToolsetAction(EntityUid user, Entity<ActionComponent> action)
    {
        if (!TryComp<VehicleOperatorComponent>(user, out var vehicleOperator)
            || vehicleOperator.Vehicle is not { } vehicle
            || !HasComp<MechComponent>(vehicle))
            return true;

        return GetEvent(action) is not BorgModuleActionSelectedEvent;
    }

    private static bool IsExternalAction(Entity<ActionComponent> action)
        => action.Comp.Container != null && action.Comp.Container != action.Comp.AttachedEntity;
}
