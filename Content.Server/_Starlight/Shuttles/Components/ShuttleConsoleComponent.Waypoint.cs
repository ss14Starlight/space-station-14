using Robust.Shared.Map;

// ReSharper disable CheckNamespace
namespace Content.Server.Shuttles.Components;

public sealed partial class ShuttleConsoleComponent
{
    [DataField]
    public MapCoordinates? Waypoint;
}
