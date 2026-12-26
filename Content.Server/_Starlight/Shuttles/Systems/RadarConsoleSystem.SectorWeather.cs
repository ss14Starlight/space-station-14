using Content.Server._Starlight.Sectors.Events;
using Content.Server.Shuttles.Components;
using Content.Shared.Shuttles.Components;

// ReSharper disable CheckNamespace
namespace Content.Server.Shuttles.Systems;

public sealed partial class RadarConsoleSystem
{
    [SubscribeLocalEvent]
    private void OnSectorWeatherChanged(SectorWeatherChangedEvent ev)
    {
        var query = EntityQueryEnumerator<RadarConsoleComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            UpdateState(uid, comp);
        }
    }
}
