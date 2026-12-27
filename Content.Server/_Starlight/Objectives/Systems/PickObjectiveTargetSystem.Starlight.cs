using Content.Server._Starlight.Objectives.Targeting;
using Content.Server.Objectives.Components;
using Content.Shared._Starlight.Railroading.Events;
using Content.Shared._Starlight.Railroading.Components;
using Content.Shared.Mind.Filters;

// ReSharper disable once CheckNamespace
namespace Content.Server.Objectives.Systems;

public sealed partial class PickObjectiveTargetSystem
{
    private static readonly SharedObjectiveHolderMindFilter _sharedObjectiveHolderFilter = new();

    private void OnMapInit(Entity<PickRandomPersonComponent> ent, ref MapInitEvent args)
    {
        var noObjectiveTarget = new BodyMindFilter { Whitelist = { Components = ["NoObjectiveTarget"] }, Inverted = true };
        ent.Comp.Filters.Add(noObjectiveTarget);
        ent.Comp.Filters.Add(_sharedObjectiveHolderFilter);
    }

    private void OnRailroadingAssigned(Entity<PickRandomPersonComponent> ent, ref RailroadingAssignedEvent args)
    {
        if (!HasComp<RailroadableComponent>(args.Subject))
            return;

        // invalid objective prototype
        if (!TryComp<TargetObjectiveComponent>(ent, out var target))
        {
            args.Cancelled = true;
            return;
        }

        // target already assigned
        if (target.Target != null)
            return;

        // couldn't find a target :(
        if (_target.PickFromPool(ent.Comp.Pool, ent.Comp.Filters, args.Subject) is not { } picked)
        {
            args.Cancelled = true;
            return;
        }

        _objective.SetTarget(ent, picked, target);
    }
}
