using Content.Shared._Starlight.Sectors;
using Content.Shared.Shuttles.Systems;
using Content.Shared.Shuttles.UI.MapObjects;
using Content.Shared.Timing;

// ReSharper disable CheckNamespace
namespace Content.Shared.Shuttles.BUIStates;

public sealed partial class ShuttleMapInterfaceState
{
    public Dictionary<SpaceSector, string> SectorWeatherEvents = new();

    public ShuttleMapInterfaceState(
        FTLState ftlState,
        StartEndTime ftlTime,
        List<ShuttleBeaconObject> destinations,
        List<ShuttleExclusionObject> exclusions,
        Dictionary<SpaceSector, string>? sectorWeatherEvents)
        : this(ftlState, ftlTime, destinations, exclusions)
    {
        SectorWeatherEvents = sectorWeatherEvents ?? new Dictionary<SpaceSector, string>();
    }
}
