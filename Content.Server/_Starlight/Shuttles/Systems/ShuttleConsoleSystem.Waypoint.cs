using Content.Server.Shuttles.Components;
using Content.Shared.Shuttles.Events;

// ReSharper disable CheckNamespace
namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleConsoleSystem
{
    #region Starlight
    private void OnWaypointMessage(Entity<ShuttleConsoleComponent> ent, ref ShuttleConsoleWaypointMessage args)
    {
        if (args.Coords is { } coordinates &&
            (!float.IsFinite(coordinates.X) || !float.IsFinite(coordinates.Y)))
        {
            _sawmill.Warning($"Rejected non-finite waypoint for shuttle console {ToPrettyString(ent.Owner)}.");
            return;
        }

        ent.Comp.Waypoint = args.Coords;
    }
    #endregion
}
