using Content.Server.Sectors.Events;
using Content.Server.Sectors.Systems;
using Content.Shared.Shuttles.BUIStates;

// ReSharper disable CheckNamespace
namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleConsoleSystem
{
    [Dependency] private SectorWeatherSystem _sectorWeather = default!;

    [SubscribeLocalEvent]
    private void OnSectorWeatherChanged(SectorWeatherChangedEvent ev) => RefreshShuttleConsoles();

    private NavInterfaceState WithSectorWeather(NavInterfaceState state)
    {
        state.SectorWeatherEvents = _sectorWeather.GetHazardWeatherSnapshot();
        return state;
    }
}
