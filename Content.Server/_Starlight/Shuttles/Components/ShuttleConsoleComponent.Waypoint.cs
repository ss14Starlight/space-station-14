using System.Numerics;

// ReSharper disable CheckNamespace
namespace Content.Server.Shuttles.Components;

public sealed partial class ShuttleConsoleComponent
{
    [DataField]
    public Vector2? Waypoint;
}
