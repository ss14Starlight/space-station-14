using Content.Shared._Starlight.Explosion.Components;
using Content.Shared.Tag;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Explosion;

public sealed partial class SootSystem : EntitySystem
{
    private static readonly ProtoId<TagPrototype> WallTag = "Wall";
    private static readonly ProtoId<TagPrototype> WindowTag = "Window";

    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private TagSystem _tags = default!;

    /// <summary>
    /// Returns true when the tile or a wall right next to it has soot.
    /// </summary>
    public bool HasSoot(EntityUid gridUid, Vector2i tile)
    {
        if (!TryComp<SootGridComponent>(gridUid, out var soot) || soot.Tiles.Count == 0)
            return false;

        if (soot.Tiles.ContainsKey(tile))
            return true;

        for (var dx = -1; dx <= 1; dx++)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                var next = tile + new Vector2i(dx, dy);
                if (soot.Tiles.ContainsKey(next) && IsWallTile(gridUid, next))
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Removes a share of the soot on a tile and the walls right next to it. Returns true when there was any.
    /// </summary>
    public bool CleanTile(EntityUid gridUid, Vector2i tile, byte amount = 255)
    {
        if (!TryComp<SootGridComponent>(gridUid, out var soot) || soot.Tiles.Count == 0)
            return false;

        var cleaned = CleanOne(soot, tile, amount);
        for (var dx = -1; dx <= 1; dx++)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                var next = tile + new Vector2i(dx, dy);
                if ((dx != 0 || dy != 0) && soot.Tiles.ContainsKey(next) && IsWallTile(gridUid, next))
                    cleaned |= CleanOne(soot, next, amount);
            }
        }

        if (cleaned)
            Dirty(gridUid, soot);

        return cleaned;
    }

    private static bool CleanOne(SootGridComponent soot, Vector2i tile, byte amount)
    {
        if (!soot.Tiles.TryGetValue(tile, out var current))
            return false;

        if (current <= amount)
            soot.Tiles.Remove(tile);
        else
            soot.Tiles[tile] = (byte) (current - amount);

        return true;
    }

    /// <summary>
    /// True when a wall or a full window stands on the tile.
    /// </summary>
    public bool IsWallTile(EntityUid gridUid, Vector2i tile)
    {
        if (!TryComp<MapGridComponent>(gridUid, out var grid))
            return false;

        var anchored = _map.GetAnchoredEntitiesEnumerator(gridUid, grid, tile);
        while (anchored.MoveNext(out var ent))
        {
            if (_tags.HasTag(ent.Value, WallTag) || _tags.HasTag(ent.Value, WindowTag))
                return true;
        }

        return false;
    }
}
