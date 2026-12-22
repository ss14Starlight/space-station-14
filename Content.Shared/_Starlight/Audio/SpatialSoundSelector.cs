using System.Numerics;
using Robust.Shared.Map;

namespace Content.Shared._Starlight.Audio;

public static class SpatialSoundSelector
{
    public static List<int> Select(
        IReadOnlyList<MapCoordinates> candidates,
        IReadOnlyList<MapCoordinates> recent,
        int maximum,
        float minimumDistance)
    {
        if (maximum <= 0 || candidates.Count == 0)
            return new List<int>();

        var totals = new Dictionary<MapId, (Vector2 Position, int Count)>();
        foreach (var candidate in candidates)
        {
            if (totals.TryGetValue(candidate.MapId, out var total))
                totals[candidate.MapId] = (total.Position + candidate.Position, total.Count + 1);
            else
                totals.Add(candidate.MapId, (candidate.Position, 1));
        }

        var centers = new Dictionary<MapId, Vector2>(totals.Count);
        foreach (var (mapId, total) in totals)
            centers[mapId] = total.Position / total.Count;

        var selected = new List<int>(Math.Min(maximum, candidates.Count));
        var alreadySelected = new bool[candidates.Count];
        var minimumDistanceSquared = minimumDistance * minimumDistance;

        while (selected.Count < maximum)
        {
            var bestIndex = -1;
            var bestDistance = float.NegativeInfinity;

            for (var i = 0; i < candidates.Count; i++)
            {
                if (alreadySelected[i])
                    continue;

                var candidate = candidates[i];
                var nearestDistance = float.PositiveInfinity;
                var hasReference = false;

                foreach (var previous in recent)
                {
                    if (previous.MapId != candidate.MapId)
                        continue;

                    nearestDistance = MathF.Min(nearestDistance,
                        Vector2.DistanceSquared(previous.Position, candidate.Position));
                    hasReference = true;
                }

                foreach (var selectedIndex in selected)
                {
                    var previous = candidates[selectedIndex];
                    if (previous.MapId != candidate.MapId)
                        continue;

                    nearestDistance = MathF.Min(nearestDistance,
                        Vector2.DistanceSquared(previous.Position, candidate.Position));
                    hasReference = true;
                }

                if (hasReference && nearestDistance < minimumDistanceSquared)
                    continue;

                var distance = hasReference
                    ? nearestDistance
                    : Vector2.DistanceSquared(candidate.Position, centers[candidate.MapId]);

                if (distance <= bestDistance)
                    continue;

                bestIndex = i;
                bestDistance = distance;
            }

            if (bestIndex == -1)
                break;

            alreadySelected[bestIndex] = true;
            selected.Add(bestIndex);
        }

        return selected;
    }
}
