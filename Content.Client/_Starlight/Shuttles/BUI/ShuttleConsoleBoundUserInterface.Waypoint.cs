using Content.Shared._Starlight.Shuttles.Events;
using Content.Shared.Shuttles.Events;
using Robust.Shared.Map;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.BUI;

public sealed partial class ShuttleConsoleBoundUserInterface
{
    partial void InitializeWaypoint()
        => _window!.WaypointChanged += OnWaypointChanged;

    private void OnWaypointChanged(MapCoordinates? coordinates)
        => SendMessage(new ShuttleConsoleWaypointMessage { Coords = coordinates });
}
