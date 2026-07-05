using System.Numerics;
using Content.Shared.Shuttles.Events;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.BUI;

public sealed partial class ShuttleConsoleBoundUserInterface
{
    partial void InitializeWaypoint()
        => _window!.WaypointChanged += OnWaypointChanged;

    private void OnWaypointChanged(Vector2? coordinates)
        => SendMessage(new ShuttleConsoleWaypointMessage { Coords = coordinates });
}
