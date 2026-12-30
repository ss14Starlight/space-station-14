using Content.Server._Starlight.Sectors.Systems;
using Content.Shared._Starlight.Sectors;

namespace Content.Server._Starlight.Sectors.Components;

/// <summary>
/// Stores active sector weather state on a map entity so map save/load preserves it.
/// </summary>
[RegisterComponent, Access(typeof(SectorWeatherSystem))]
public sealed partial class SectorWeatherPersistenceComponent : Component
{
    [DataField]
    public Dictionary<SpaceSector, string> ActiveWeather = new();

    /// <summary>
    /// False identifies legacy snapshots copied onto every map before weather was map-scoped.
    /// </summary>
    [DataField]
    public bool MapScoped;
}
