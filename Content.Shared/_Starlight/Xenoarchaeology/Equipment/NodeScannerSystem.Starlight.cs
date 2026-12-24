using Content.Shared.Xenoarchaeology.Equipment.Components;
using Robust.Shared.Map;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Xenoarchaeology.Equipment;

public sealed partial class NodeScannerSystem
{
    /// <summary>
    /// Gets the coordinates of the artifact a scanner is linked to.
    /// If the artifact was deleted while still linked, unlinks the scanner and returns false.
    /// </summary>
    private bool TryGetLinkedArtifactCoordinates(EntityUid scanner, NodeScannerConnectedComponent connected, out EntityCoordinates coordinates)
    {
        if (TryComp(connected.AttachedTo, out TransformComponent? xform))
        {
            coordinates = xform.Coordinates;
            return true;
        }

        coordinates = default;

        // The client may simply not know about the artifact, so leave unlinking to the server.
        if (_net.IsServer)
            RemCompDeferred(scanner, connected);

        return false;
    }
}
