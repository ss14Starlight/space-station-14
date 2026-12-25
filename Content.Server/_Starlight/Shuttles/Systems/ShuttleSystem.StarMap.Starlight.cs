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
    [Dependency] private StarMapCoordinateSystem _starMapCoordinates = default!;

    private const int FTLExclusionProximityAttempts = 16;
    private static readonly TimeSpan _ftlExclusionArrivalRetryInterval = TimeSpan.FromSeconds(1);

    public bool CacheStarMapTravelRoute(EntityUid shuttleUid, EntityUid sourceMapUid, EntityUid targetMapUid)
    {
        if (!TryComp(shuttleUid, out FTLComponent? ftl) ||
            !_starMapCoordinates.TryGetMapCoordinate(sourceMapUid, out var sourcePosition) ||
            !_starMapCoordinates.TryGetMapCoordinate(targetMapUid, out var targetPosition))
            return false;

        ftl.HasStarMapTravelRoute = true;
        ftl.StarMapTravelStart = sourcePosition;
        ftl.StarMapTravelTarget = targetPosition;
        ftl.StarMapTravelTargetMapUid = targetMapUid;
        ftl.StarMapTravelTargetName = _starMapCoordinates.GetDestinationName(targetMapUid);
        return true;
    }

    private float GetStarMapTravelTime(EntityUid shuttleUid, EntityUid targetMapUid)
        => _starMapCoordinates.GetTravelTime(shuttleUid, targetMapUid, DefaultTravelTime, DefaultArrivalTime);

    public bool TryGetFTLProximityCoordinates(
        EntityUid shuttleUid,
        EntityUid targetUid,
        out EntityCoordinates coordinates,
        out Angle angle)
        => TryGetFTLProximity(
            shuttleUid,
            new EntityCoordinates(targetUid, Vector2.Zero),
            out coordinates,
            out angle,
            zeroVelocity: false);

    public StartEndTime GetStarMapTravelTimeWindow(FTLComponent ftl)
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

    public float GetStarMapTravelProgress(FTLComponent ftl)
        => GetStarMapTravelTimeWindow(ftl).ProgressAt(_gameTiming.CurTime);

    private bool TryGetFTLProximityOutsideExclusions(
        EntityUid shuttleUid,
        EntityCoordinates targetCoordinates,
        out EntityCoordinates coordinates,
        out Angle angle)
    {
        coordinates = EntityCoordinates.Invalid;
        angle = Angle.Zero;
        for (var attempt = 0; attempt < FTLExclusionProximityAttempts; attempt++)
        {
            if (!TryGetFTLProximity(shuttleUid, targetCoordinates, out coordinates, out angle))
                return false;

            if (_console.IsFTLExclusionFree(coordinates))
                return true;
        }

        return false;
    }

    private void DelayFTLArrivalForExclusion(Entity<FTLComponent, ShuttleComponent> entity)
    {
        var ftl = entity.Comp1;
        if (!ftl.FTLExclusionArrivalWarningLogged)
        {
            Log.Warning($"Delaying FTL arrival for {ToPrettyString(entity.Owner)} because no approach is clear of exclusion zones.");
            ftl.FTLExclusionArrivalWarningLogged = true;
            _console.RefreshShuttleConsoles(entity.Owner);
        }

        ftl.StateTime = StartEndTime.FromCurTime(_gameTiming, _ftlExclusionArrivalRetryInterval);
        Dirty(entity.Owner, ftl);
    }

    public bool AbortFTLToCoordinates(EntityUid shuttleUid, EntityCoordinates coordinates)
    {
        if (!coordinates.IsValid(EntityManager) ||
            !TryComp(shuttleUid, out FTLComponent? ftl))
        {
            return false;
        }

        if (!ftl.HasStarMapTravelRoute ||
            (ftl.State != FTLState.Travelling && ftl.State != FTLState.Arriving) ||
            (ftl.StarMapAbortInProgress &&
                !(ftl.State == FTLState.Arriving && ftl.FTLExclusionArrivalWarningLogged)))
            return false;

        _audio.Stop(ftl.StartupStream);
        _audio.Stop(ftl.TravelStream);
        ftl.TargetCoordinates = coordinates;
        ftl.TargetAngle = Angle.Zero;
        ftl.SourceMapUid = _mapSystem.GetMap(_transform.GetMapId(coordinates));
        ftl.PriorityTag = null;
        ftl.DockOnArrival = false;
        ftl.ExcludedDockPriorityTag = null;
        ftl.RequiredDockPriorityTag = null;
        ftl.ValidateFTLExclusionOnArrival = true;
        ftl.FTLExclusionArrivalWarningLogged = false;
        ftl.StarMapAbortInProgress = true;
        ftl.State = FTLState.Arriving;
        ftl.StateTime = StartEndTime.FromCurTime(_gameTiming, TimeSpan.Zero);
        Dirty(shuttleUid, ftl);
        _console.RefreshShuttleConsoles(shuttleUid);
        return true;
    }
}
