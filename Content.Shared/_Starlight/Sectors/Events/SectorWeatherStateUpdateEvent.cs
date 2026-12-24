using Content.Shared._Starlight.Sectors;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Sectors.Events;

[Serializable, NetSerializable]
public sealed partial class SectorWeatherStateUpdateEvent : EntityEventArgs
{
    public readonly MapId MapId;
    public readonly Dictionary<SpaceSector, string> ActiveWeather;

    public SectorWeatherStateUpdateEvent(MapId mapId, Dictionary<SpaceSector, string> activeWeather)
    {
        MapId = mapId;
        ActiveWeather = activeWeather;
    }
}