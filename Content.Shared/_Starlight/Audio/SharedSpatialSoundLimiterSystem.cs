using System.Linq;
using System.Numerics;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._Starlight.Audio;

public sealed partial class SharedSpatialSoundLimiterSystem : EntitySystem
{
    private const int MaxServerSoundsPerSecond = 20;
    private const int MaxPredictedSoundsPerSecond = 10;

    private static readonly TimeSpan _soundWindow = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan _batchDelay = TimeSpan.FromMilliseconds(50);
    private static readonly float _minimumSoundDistance = AudioParams.Default.MaxDistance;

    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly List<PendingSound> _pending = new();
    private readonly Queue<PlayedSound> _recentServerSounds = new();
    private readonly Queue<PlayedSound> _recentPredictedSounds = new();
    private TimeSpan? _flushAt;

    public void PlayLimitedSound(
        EntityUid source,
        SoundSpecifier sound,
        AudioParams? audioParams = null,
        EntityUid? user = null,
        bool predicted = false)
    {
        var transform = Transform(source);
        var coordinates = transform.Coordinates;
        var mapCoordinates = _transform.GetMapCoordinates(source, transform);
        var parameters = audioParams ?? sound.Params;

        if (!_net.IsServer)
        {
            if (predicted)
                PlayPredictedLocally(source, user, sound, parameters, mapCoordinates);

            return;
        }

        _pending.Add(new PendingSound(coordinates, mapCoordinates, sound, parameters, user, predicted));
        _flushAt ??= _timing.CurTime + _batchDelay;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_net.IsServer
            || _pending.Count == 0
            || _flushAt is not { } flushAt
            || _timing.CurTime < flushAt)
        {
            return;
        }

        var now = _timing.CurTime;
        _flushAt = null;
        PruneRecent(_recentServerSounds, now);

        for (var i = _pending.Count - 1; i >= 0; i--)
        {
            var parent = _pending[i].Coordinates.EntityId;
            if (Exists(parent) && !EntityManager.IsQueuedForDeletion(parent))
                continue;

            _pending.RemoveAt(i);
        }

        if (_pending.Count == 0)
            return;

        var available = MaxServerSoundsPerSecond - _recentServerSounds.Count;
        if (available <= 0)
        {
            _pending.Clear();
            return;
        }

        var positions = new MapCoordinates[_pending.Count];
        for (var i = 0; i < _pending.Count; i++)
            positions[i] = _pending[i].MapCoordinates;

        var recentPositions = new MapCoordinates[_recentServerSounds.Count];
        var recentIndex = 0;
        foreach (var recent in _recentServerSounds)
            recentPositions[recentIndex++] = recent.Coordinates;

        var selected = SpatialSoundSelector.Select(positions, recentPositions, available, _minimumSoundDistance);
        foreach (var index in selected)
        {
            var candidate = _pending[index];
            if (!Exists(candidate.Coordinates.EntityId)
                || EntityManager.IsQueuedForDeletion(candidate.Coordinates.EntityId))
            {
                continue;
            }

            var playback = candidate.Predicted
                ? _audio.PlayPredicted(candidate.Sound, candidate.Coordinates, candidate.User, candidate.AudioParams)
                : _audio.PlayPvs(candidate.Sound, candidate.Coordinates, candidate.AudioParams);

            if (playback != null)
                _recentServerSounds.Enqueue(new PlayedSound(now, candidate.MapCoordinates));
        }

        _pending.Clear();
    }

    private void PlayPredictedLocally(
        EntityUid source,
        EntityUid? user,
        SoundSpecifier sound,
        AudioParams audioParams,
        MapCoordinates coordinates)
    {
        var now = _timing.CurTime;
        PruneRecent(_recentPredictedSounds, now);

        if (_recentPredictedSounds.Count >= MaxPredictedSoundsPerSecond)
            return;

        var minimumDistanceSquared = _minimumSoundDistance * _minimumSoundDistance;
        if (_recentPredictedSounds
            .Where(recent => recent.Coordinates.MapId == coordinates.MapId)
            .Any(recent => Vector2.DistanceSquared(recent.Coordinates.Position, coordinates.Position) < minimumDistanceSquared))
            return;

        if (_audio.PlayPredicted(sound, source, user, audioParams) != null)
            _recentPredictedSounds.Enqueue(new PlayedSound(now, coordinates));
    }

    private static void PruneRecent(Queue<PlayedSound> sounds, TimeSpan now)
    {
        while (sounds.Count > 0 && now - sounds.Peek().Time >= _soundWindow)
            sounds.Dequeue();
    }

    private readonly record struct PendingSound(
        EntityCoordinates Coordinates,
        MapCoordinates MapCoordinates,
        SoundSpecifier Sound,
        AudioParams AudioParams,
        EntityUid? User,
        bool Predicted);

    private readonly record struct PlayedSound(TimeSpan Time, MapCoordinates Coordinates);
}
