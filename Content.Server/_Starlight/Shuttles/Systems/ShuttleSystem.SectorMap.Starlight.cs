// ReSharper disable CheckNamespace

using System.Numerics;
using Content.Server._Starlight.Shuttles.Systems;
using Content.Shared.Shuttles.Components;
using Content.Shared.Shuttles.Systems;
using Content.Shared.Timing;
using Robust.Shared.Map;

namespace Content.Server.Shuttles.Systems;

public sealed partial class ShuttleSystem
{
    [Dependency] private SectorCoordinateSystem _sectorCoordinates = default!;

    public bool CacheSectorTravelRoute(EntityUid shuttleUid, EntityUid sourceMapUid, EntityUid targetMapUid)
    {
        if (!TryComp(shuttleUid, out FTLComponent? ftl) ||
            !_sectorCoordinates.TryGetMapCoordinate(sourceMapUid, out var sourcePosition) ||
            !_sectorCoordinates.TryGetMapCoordinate(targetMapUid, out var targetPosition))
            return false;

        ftl.HasSectorTravelRoute = true;
        ftl.SectorTravelStart = sourcePosition;
        ftl.SectorTravelTarget = targetPosition;
        ftl.SectorTravelTargetMapUid = targetMapUid;
        ftl.SectorTravelTargetName = _sectorCoordinates.GetDestinationName(targetMapUid);
        return true;
    }

    private float GetSectorTravelTime(EntityUid shuttleUid, EntityUid targetMapUid)
        => _sectorCoordinates.GetTravelTime(shuttleUid, targetMapUid, DefaultTravelTime, DefaultArrivalTime);

    public bool TryGetFTLProximityCoordinates(
        EntityUid shuttleUid,
        EntityUid targetUid,
        out EntityCoordinates coordinates,
        out Angle angle)
        => TryGetFTLProximity(
            shuttleUid,
            new EntityCoordinates(targetUid, Vector2.Zero),
            out coordinates,
            out angle);

    public StartEndTime GetSectorTravelTimeWindow(FTLComponent ftl)
    {
        var travelDuration = MathF.Max(DefaultArrivalTime, ftl.TravelTime);
        var travelStart = ftl.State switch
        {
            FTLState.Starting => ftl.StateTime.End,
            FTLState.Travelling => ftl.StateTime.Start,
            FTLState.Arriving => ftl.StateTime.Start - TimeSpan.FromSeconds(travelDuration - DefaultArrivalTime),
            _ => ftl.StateTime.Start,
        };

        return StartEndTime.FromStartDuration(travelStart, TimeSpan.FromSeconds(travelDuration));
    }

    public float GetSectorTravelProgress(FTLComponent ftl)
        => GetSectorTravelTimeWindow(ftl).ProgressAt(_gameTiming.CurTime);

    public bool AbortFTLToCoordinates(EntityUid shuttleUid, EntityCoordinates coordinates)
    {
        if (!coordinates.IsValid(EntityManager) ||
            !TryComp(shuttleUid, out FTLComponent? ftl) ||
            ftl.State != FTLState.Travelling)
        {
            return false;
        }

        _audio.Stop(ftl.StartupStream);
        _audio.Stop(ftl.TravelStream);
        ftl.TargetCoordinates = coordinates;
        ftl.TargetAngle = Angle.Zero;
        ftl.SourceMapUid = _mapSystem.GetMap(_transform.GetMapId(coordinates));
        ftl.PriorityTag = null;
        ftl.DockOnArrival = false;
        ftl.ExcludedDockPriorityTag = null;
        ftl.RequiredDockPriorityTag = null;
        ftl.State = FTLState.Arriving;
        ftl.StateTime = StartEndTime.FromCurTime(_gameTiming, TimeSpan.Zero);
        Dirty(shuttleUid, ftl);
        _console.RefreshShuttleConsoles(shuttleUid);
        return true;
    }
}
