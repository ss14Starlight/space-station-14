// ReSharper disable CheckNamespace

using Content.Shared._Starlight.Shuttles.Events;
using Content.Shared._Starlight.Shuttles;

namespace Content.Client.Shuttles.BUI;

public sealed partial class ShuttleConsoleBoundUserInterface
{
    private void OnStarMapDestinationRequest(NetEntity destination)
        => SendMessage(new ShuttleConsoleStarMapDestinationMessage { Destination = destination });

    private void OnStarMapCoordinateRequest(StarMapCoordinate coordinates)
        => SendMessage(new ShuttleConsoleStarMapPointMessage { Coordinates = coordinates });

    private void OnStarMapAbortRequest()
        => SendMessage(new ShuttleConsoleStarMapAbortMessage());
}
