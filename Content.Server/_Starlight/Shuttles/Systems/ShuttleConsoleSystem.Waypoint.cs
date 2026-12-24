using Content.Server.Shuttles.Components;
using Content.Shared._Starlight.Shuttles.Events;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Events;
using Robust.Shared.Map;

// ReSharper disable CheckNamespace
namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleConsoleSystem
{
    #region Starlight
    private NavInterfaceState WithWaypoint(NavInterfaceState state, EntityUid consoleUid)
    {
        if (TryComp(consoleUid, out ShuttleConsoleComponent? console))
            state.Waypoint = console.Waypoint;

        return state;
    }

    private void OnWaypointMessage(Entity<ShuttleConsoleComponent> ent, ref ShuttleConsoleWaypointMessage args)
    {
        if (args.Coords is { } coordinates &&
            (coordinates.MapId == MapId.Nullspace ||
             !float.IsFinite(coordinates.Position.X) ||
             !float.IsFinite(coordinates.Position.Y)))
        {
            _sawmill.Warning($"Rejected invalid waypoint for shuttle console {ToPrettyString(ent.Owner)}.");
            return;
        }

        if (ent.Comp.Waypoint == args.Coords)
            return;

        ent.Comp.Waypoint = args.Coords;
        RefreshShuttleConsoles();
    }
    #endregion
}
