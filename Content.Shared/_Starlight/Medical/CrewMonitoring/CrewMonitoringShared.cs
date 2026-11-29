using Content.Shared.Medical.SuitSensor;
using Robust.Shared.Map; // Starlight
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Medical.CrewMonitoring;

[Serializable, NetSerializable]
public sealed partial class CrewMonitoringUpdateFilterRequestMessage : BoundUserInterfaceMessage
{
    public string TrackingImplant;

    public CrewMonitoringUpdateFilterRequestMessage(string trackingImplant) => TrackingImplant = trackingImplant;
}

[Serializable, NetSerializable]
public sealed partial class CrewMonitoringWarpRequestMessage : BoundUserInterfaceMessage
{
    public NetCoordinates Coordinates;

    public CrewMonitoringWarpRequestMessage(NetCoordinates coordinates)
    {
        Coordinates = coordinates;
    }
}

[Serializable, NetSerializable]
public enum CrewMonitorLayers
{
    /// <summary>
    ///     Renders as frame with an 'off' screen.
    /// </summary>
    Frame,
    /// <summary>
    ///     Renders as simple animated sreen.
    /// </summary>
    Powered,
    /// <summary>
    ///     When a patient is critial/dead.
    /// </summary>
    Alert,
}

[Serializable, NetSerializable]
public enum CrewMonitorVisuals
{
    Alert,
}
