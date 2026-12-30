using System.Numerics;
using Content.Shared.Charges.Systems;
using Content.Shared.Examine;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Interaction;
using Content.Shared.Light.Components;
using Content.Shared.Light.EntitySystems;
using Content.Shared.Maps;
using Content.Shared.Parallax.Biomes;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.Blackstar;

public sealed partial class BlackstarTargetingSystem : EntitySystem
{
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private OccluderSystem _occluder = default!;
    [Dependency] private SharedRoofSystem _roof = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private SharedChargesSystem _charges = default!;
    [Dependency] private IGameTiming _timing = default!;

    [Dependency] private EntityQuery<BiomeComponent> _biomeQuery = default!;
    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;
    [Dependency] private EntityQuery<RoofComponent> _roofQuery = default!;
    [Dependency] private EntityQuery<BlindableComponent> _blindableQuery = default!;

    public static TimeSpan OverheadTime(BlackstarAirstrikeComponent strike)
        => strike.ImpactTime - strike.FallTime + TimeSpan.FromSeconds(strike.ReleaseDistance / strike.Speed);

    public static Vector2 BombPath(BlackstarAirstrikeComponent strike, float progress)
    {
        var distance = strike.ReleaseDistance;
        // Match release speed but keep some forward travel through the final frame.
        var drag = Math.Max(1, strike.Speed * (float) strike.FallTime.TotalSeconds / distance);
        var left = 1 - progress;
        var remaining = 0.5f * distance * (left + MathF.Pow(left, 2 * drag - 1));
        return -strike.Heading * remaining;
    }

    [SubscribeLocalEvent]
    private void OnExamine(Entity<BlackstarSupportRadioComponent> radio, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString("blackstar-radio-distance", ("range", radio.Comp.Range)));
        if (_charges.IsEmpty(radio.Owner))
            args.PushMarkup(Loc.GetString("blackstar-radio-empty"));
        else if (radio.Comp.ReadyAt > _timing.CurTime)
        {
            var seconds = Math.Ceiling((radio.Comp.ReadyAt - _timing.CurTime).TotalSeconds);
            args.PushMarkup(Loc.GetString("blackstar-radio-cooldown", ("seconds", seconds)));
        }
        else
            args.PushMarkup(Loc.GetString("blackstar-radio-ready"));
    }

    /// <summary>
    /// Both the local reticle and the server use the same tile snap, sight line and exterior.
    /// The caller can designate the visible face of a wall, but not a tile behind it.
    /// </summary>
    public string? GetTargetError(EntityUid user, MapCoordinates cursor, BlackstarSupportRadioComponent radio, out BlackstarTarget target)
    {
        target = default;
        var xform = Transform(user);
        if (xform.MapUid is not { } planet || xform.GridUid != planet || cursor.MapId != xform.MapID
            || !_biomeQuery.HasComp(planet) || !_gridQuery.TryComp(planet, out var grid))
            return "blackstar-radio-planet";

        var origin = _transform.GetMapCoordinates(user, xform);
        var range = radio.Range;
        if (!float.IsFinite(cursor.X) || !float.IsFinite(cursor.Y)
            || Vector2.DistanceSquared(cursor.Position, origin.Position) > (range + 1) * (range + 1))
            return "blackstar-radio-range";

        var from = _map.GetTileRef(planet, grid, origin);
        var to = _map.GetTileRef(planet, grid, cursor);
        var mark = _map.GridTileToWorld(planet, grid, to.GridIndices);
        var offset = mark.Position - origin.Position;
        if (offset.LengthSquared() > range * range)
            return "blackstar-radio-range";

        if (!IsSurface(planet, from, origin) || !IsSurface(planet, to, mark))
            return "blackstar-radio-surface";

        _roofQuery.TryComp(planet, out var roofs);
        if (roofs != null && _roof.IsRooved((planet, grid, roofs), from.GridIndices))
            return "blackstar-radio-sky";

        if (_blindableQuery.TryComp(user, out var blind) && blind.IsBlind
            || !_occluder.InRangeUnoccluded(origin, mark, range, ignoreTouching: true))
            return "blackstar-radio-sight";

        var heading = Vector2.Normalize(radio.Approach);
        if (!float.IsFinite(heading.X) || !float.IsFinite(heading.Y))
            return "blackstar-radio-surface";

        var impact = mark;
        if (IsCovered((planet, grid), roofs, to))
        {
            // Strike the exposed face visible to the caller. Let normal blast propagation
            // deal with the outer wall and any occupants behind it.
            var line = new GridLineEnumerator(from.GridIndices, to.GridIndices);
            while (line.MoveNext())
            {
                var tile = _map.GetTileRef(planet, grid, line.Current);
                if (IsCovered((planet, grid), roofs, tile))
                    break;

                impact = _map.GridTileToWorld(planet, grid, line.Current);
            }

            if (impact == mark || !IsSurface(planet, _map.GetTileRef(planet, grid, impact), impact))
                return "blackstar-radio-surface";
        }

        target = new BlackstarTarget(mark, impact, heading);
        return null;
    }

    public bool CanImpact(EntityUid planet, MapCoordinates point)
    {
        if (!_biomeQuery.HasComp(planet) || !_gridQuery.TryComp(planet, out var grid))
            return false;

        var tile = _map.GetTileRef(planet, grid, point);
        _roofQuery.TryComp(planet, out var roofs);
        return IsSurface(planet, tile, point) && !IsCovered((planet, grid), roofs, tile);
    }

    private bool IsSurface(EntityUid planet, TileRef tile, MapCoordinates point)
        => !tile.Tile.IsEmpty && !_turf.IsSpace(tile)
            && _map.TryFindGridAt(point, out var uid, out _) && uid == planet;

    private bool IsCovered(Entity<MapGridComponent> planet, RoofComponent? roofs, TileRef tile)
        => roofs != null && _roof.IsRooved((planet.Owner, planet.Comp, roofs), tile.GridIndices)
            || _turf.IsTileBlocked(tile, SharedInteractionSystem.InRangeUnobstructedMask);
}

public readonly record struct BlackstarTarget(MapCoordinates Mark, MapCoordinates Impact, Vector2 Heading);
