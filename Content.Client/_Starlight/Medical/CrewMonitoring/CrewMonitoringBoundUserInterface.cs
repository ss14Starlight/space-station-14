// ReSharper disable CheckNamespace
using Content.Shared._Starlight.Medical.CrewMonitoring;
using Content.Shared.Medical.CrewMonitoring;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Client.Medical.CrewMonitoring;

public sealed partial class CrewMonitoringBoundUserInterface : BoundUserInterface
{
    private void UpdateFilter()
    {
        if (EntMan.TryGetComponent<CrewMonitoringFilterComponent>(Owner, out var component))
        {
            _menu!.PopulateTrackingFilters(component.AllowedTrackingImplants, component.ShownTrackingImplant);
        }
    }

    private void OnFilterSelected(string trackingImplant) => SendMessage(new CrewMonitoringUpdateFilterRequestMessage(trackingImplant));

    private void OnMapClicked(EntityCoordinates coordinates)
    {
        var local = _playerManager.LocalEntity;

        if (local is null || !EntMan.HasComponent<StationAiHeldComponent>(local.Value))
            return;

        var netCoordinates = EntMan.GetNetCoordinates(coordinates);
        SendMessage(new CrewMonitoringWarpRequestMessage(netCoordinates));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (_menu != null)
            {
                _menu.MapClicked -= OnMapClicked;
                _menu.FilterSelected -= OnFilterSelected;
                _menu.DisposePopOut();
                _menu = null;
            }
        }

        base.Dispose(disposing);
    }
}
