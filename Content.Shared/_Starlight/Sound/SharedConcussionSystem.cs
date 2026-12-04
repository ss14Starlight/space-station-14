using System.Numerics;
using Content.Shared.Explosion.Components;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Shared._Starlight.Sound;

public abstract partial class SharedConcussionSystem : EntitySystem
{
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _xform = default!;

    private const float FullIntensity = 5f;
    private const float EdgeReach = 3f;

    /// <summary>
    /// How concussed the entity is right now, from 0 to 1.
    /// </summary>
    public float GetCurrent(EntityUid uid)
        => TryComp<ConcussionComponent>(uid, out var comp) ? GetCurrent(comp) : 0f;

    public float GetCurrent(ConcussionComponent comp)
    {
        if (comp.Strength <= 0f)
            return 0f;

        var since = (float) (Timing.CurTime - comp.Start).TotalSeconds;
        var left = since <= comp.Hold ? 1f : 1f - ((since - comp.Hold) / comp.Fade);
        return comp.Strength * Math.Clamp(left, 0f, 1f);
    }

    /// <summary>
    /// How hard the given blast hits the ears of an entity, from 0 to 1, ignoring any protection.
    /// </summary>
    protected float GetStrength(EntityUid uid, ExplosionVisualsComponent blast)
    {
        var xform = Transform(uid);
        if (xform.MapID != blast.Epicenter.MapId)
            return 0f;

        if (xform.GridUid is { } grid
            && TryComp<MapGridComponent>(grid, out var gridComp)
            && blast.Tiles.TryGetValue(grid, out var tileLists))
        {
            var tile = _map.TileIndicesFor(grid, gridComp, xform.Coordinates);
            foreach (var (iteration, tiles) in tileLists)
            {
                if (iteration < blast.Intensity.Count && tiles.Contains(tile))
                    return Math.Clamp(blast.Intensity[iteration] / FullIntensity, 0.3f, 1f);
            }
        }

        var radius = blast.Intensity.Count;
        var distance = Vector2.Distance(_xform.GetWorldPosition(xform), blast.Epicenter.Position);
        var reach = radius + EdgeReach;
        if (distance >= reach)
            return 0f;

        return 0.35f * (1f - (distance / reach));
    }
}
