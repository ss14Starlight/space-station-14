using Content.Shared.Sectors;

// ReSharper disable CheckNamespace
namespace Content.Shared.Shuttles.BUIStates;

public sealed partial class NavInterfaceState
{
    public Dictionary<SpaceSector, string> SectorWeatherEvents = new();
}
