using Content.Shared._Starlight.Sectors;
using Robust.Shared.Map;

namespace Content.Server._Starlight.Sectors.Events;

public sealed partial class SectorWeatherChangedEvent : EntityEventArgs
{
    public MapId MapId { get; }
    public SpaceSector Sector { get; }
    public string? WeatherId { get; }

    public SectorWeatherChangedEvent(MapId mapId, SpaceSector sector, string? weatherId)
    {
        MapId = mapId;
        Sector = sector;
        WeatherId = weatherId;
    }
}
