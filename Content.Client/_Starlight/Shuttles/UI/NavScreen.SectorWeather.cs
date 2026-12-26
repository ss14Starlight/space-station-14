using Content.Shared._Starlight.Sectors;
using Content.Shared._Starlight.Sectors.Prototypes;
using Content.Shared._Starlight.Shuttles.Components;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Prototypes;

// ReSharper disable CheckNamespace
namespace Content.Client.Shuttles.UI;

public sealed partial class NavScreen
{
    [Dependency] private IPrototypeManager _prototypes = default!;
    public Action<ShuttleDampingMode>? OnDampingModeChanged;
    private SharedSectorSystem _sectorSystem = default!;
    private Dictionary<SpaceSector, string> _sectorHazards = new();

    private string ResolveHazardName(string prototypeId)
        => _prototypes.TryIndex<SectorWeatherPrototype>(prototypeId, out var weather) &&
            !string.IsNullOrWhiteSpace(weather.Name)
            ? Loc.GetString(weather.Name)
            : prototypeId;
}
