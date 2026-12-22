// ReSharper disable CheckNamespace

using Content.Shared._Starlight.Shuttles.Events;
using Content.Shared._Starlight.Shuttles;

namespace Content.Client.Shuttles.BUI;

public sealed partial class ShuttleConsoleBoundUserInterface
{
    private void OnSectorDestinationRequest(NetEntity destination)
        => SendMessage(new ShuttleConsoleSectorMapDestinationMessage { Destination = destination });

    private void OnSectorCoordinateRequest(SectorCoordinate coordinates)
        => SendMessage(new ShuttleConsoleSectorMapPointMessage { Coordinates = coordinates });

    private void OnSectorAbortRequest()
        => SendMessage(new ShuttleConsoleSectorMapAbortMessage());
}
