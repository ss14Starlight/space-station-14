using Content.Shared.SurveillanceCamera.Components;
using Robust.Shared.Timing;

// ReSharper disable once CheckNamespace
namespace Content.Server.SurveillanceCamera;

/// <summary>
/// Batches camera-map marker updates for cameras that move within the same grid.
/// <para>
/// <see cref="SurveillanceCameraMapComponent"/> holds every camera on a grid (150-300 on a station) in one networked
/// dictionary. Updating a marker on every <see cref="MoveEvent"/> dirtied that whole dictionary every tick while any
/// mobile camera (a xenoborg) was moving, so every player on the station was re-sent the full camera list each tick.
/// Moves within a grid are now collected and flushed at most once per <see cref="MarkerFlushInterval"/>.
/// Grid changes, activation and power changes still update immediately.
/// </para>
/// </summary>
public sealed partial class SurveillanceCameraMapSystem
{
    [Dependency] private IGameTiming _timing = default!;

    private static readonly TimeSpan MarkerFlushInterval = TimeSpan.FromSeconds(1);

    private readonly HashSet<EntityUid> _pendingMarkerMoves = new();
    private TimeSpan _nextMarkerFlush;

    /// <summary>
    /// Queues a marker position update for a camera that moved within its current grid.
    /// </summary>
    private void QueueMarkerMove(EntityUid camera)
    {
        _pendingMarkerMoves.Add(camera);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_pendingMarkerMoves.Count == 0 || _timing.CurTime < _nextMarkerFlush)
            return;

        _nextMarkerFlush = _timing.CurTime + MarkerFlushInterval;

        foreach (var camera in _pendingMarkerMoves)
        {
            if (TerminatingOrDeleted(camera) || !TryComp<SurveillanceCameraComponent>(camera, out var comp))
                continue;

            // The camera may have left its grid since it was queued; the move handler already removed its old marker.
            // Don't let UpdateCameraMarker fall back to the map entity, which the move path never did.
            if (Transform(camera).GridUid is not { } grid || TerminatingOrDeleted(grid))
                continue;

            UpdateCameraMarker((camera, comp));
        }

        _pendingMarkerMoves.Clear();
    }
}
