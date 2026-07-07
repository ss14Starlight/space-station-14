using Content.Server.Shuttles.Components;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Events;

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
            (!float.IsFinite(coordinates.X) || !float.IsFinite(coordinates.Y)))
        {
            _sawmill.Warning($"Rejected non-finite waypoint for shuttle console {ToPrettyString(ent.Owner)}.");
            return;
        }

        if (ent.Comp.Waypoint == args.Coords)
            return;

        ent.Comp.Waypoint = args.Coords;
        RefreshShuttleConsoles();
    }
    #endregion
}
