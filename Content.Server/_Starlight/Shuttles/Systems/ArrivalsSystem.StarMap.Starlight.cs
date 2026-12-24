// ReSharper disable CheckNamespace

using Content.Server.Shuttles.Components;
using Content.Shared.CCVar;
using Content.Shared.Station.Components;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Utility;

namespace Content.Server.Shuttles.Systems;

public sealed partial class ArrivalsSystem
{
    private static readonly TimeSpan _arrivalsFtlRetryInterval = TimeSpan.FromSeconds(1);

    private void ProcessArrivalsTransfer(
        EntityUid shuttleUid,
        ArrivalsShuttleComponent arrivalsShuttle,
        ShuttleComponent shuttle,
        TransformComponent shuttleTransform,
        EntityUid arrivals,
        TransformComponent arrivalsTransform,
        TimeSpan currentTime)
    {
        if (HasComp<FTLComponent>(shuttleUid))
        {
            arrivalsShuttle.NextTransfer = currentTime + _arrivalsFtlRetryInterval;
            return;
        }

        var returningToArrivals = shuttleTransform.MapUid != arrivalsTransform.MapUid;
        var target = returningToArrivals ? arrivals : GetStationArrivalGrid(arrivalsShuttle.Station);
        if (target is not { } targetGrid)
        {
            arrivalsShuttle.NextTransfer = currentTime + TimeSpan.FromSeconds(
                _cfgManager.GetCVar(CCVars.ArrivalsCooldown));
            return;
        }

        var priorityTag = returningToArrivals ? null : ArrivalsPriorityTag;
        _shuttles.FTLToDock(shuttleUid, shuttle, targetGrid, priorityTag: priorityTag);
        if (!TryComp(shuttleUid, out FTLComponent? ftl))
        {
            arrivalsShuttle.NextTransfer = currentTime + _arrivalsFtlRetryInterval;
            return;
        }

        var (tripTime, minimumTransferDelay) =
            GetArrivalsTransferSchedule(shuttle, ftl.StartupTime, ftl.TravelTime);

        arrivalsShuttle.NextArrivalsTime = currentTime +
            (returningToArrivals ? TimeSpan.Zero : minimumTransferDelay) +
            tripTime;
        arrivalsShuttle.NextTransfer = currentTime + minimumTransferDelay;
    }

    private (TimeSpan TripTime, TimeSpan MinimumTransferDelay) GetArrivalsTransferSchedule(
        ShuttleComponent shuttle,
        float startupTime,
        float travelTime)
    {
        var tripTime = TimeSpan.FromSeconds(startupTime + travelTime);
        var arrivalsCooldown = TimeSpan.FromSeconds(_cfgManager.GetCVar(CCVars.ArrivalsCooldown));
        var ftlCooldown = shuttle.FTLCooldownOverride ??
            TimeSpan.FromSeconds(_cfgManager.GetCVar(CCVars.ArrivalsFTLCooldown));
        var minimumTransferDelay = tripTime + ftlCooldown;
        if (minimumTransferDelay < arrivalsCooldown)
            minimumTransferDelay = arrivalsCooldown;

        return (tripTime, minimumTransferDelay);
    }

    private EntityUid? GetStationArrivalGrid(EntityUid stationUid)
    {
        if (TryComp<StationDataComponent>(stationUid, out var stationData) &&
            stationData.MainGrids.TryFirstOrNull(out var mainGrid))
        {
            return mainGrid;
        }

        return _station.GetLargestGrid(stationUid);
    }
}
