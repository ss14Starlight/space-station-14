using Content.Server.Spreader;
using Content.Shared._Starlight.Shadekin;
using Content.Shared._Starlight.Shadekin.Components;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Starlight.Shadekin;

public sealed partial class DarkTileSystem : EntitySystem
{
    [Dependency] private ShadekinSystem _shadekin = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;

    [SubscribeLocalEvent]
    private void OnSpread(Entity<DarkTileComponent> ent, ref SpreadNeighborsEvent args)
    {
        if (Prototype(ent) is not { } prototype)
        {
            RemCompDeferred<ActiveEdgeSpreaderComponent>(ent);
            return;
        }

        // DarkTiles never spread in the DarkMap.
        if (_shadekin.AreWeInTheDark(ent))
        {
            RemCompDeferred<ActiveEdgeSpreaderComponent>(ent);
            return;
        }

        // For those asking what the hell is this below.
        // The awsner is, I need those to **DIE** but if they have no Neightbor i want to limit the number of GetLightExposure checks.
        // So, each tile has a random 3-8 second cooldown before the next check, Yes its will take longer to kill tiles in the middle of them however.
        // If NeighborFreeTiles has count bigger then 0, The Check below is made.
        // ? Tottal crazy person rambling there.
        if (args.NeighborFreeTiles.Count == 0)
        {
            if (_timing.CurTime < ent.Comp.NextUpdate)
                return;

            ent.Comp.NextUpdate = _timing.CurTime + TimeSpan.FromSeconds(_random.Next(3, 8));

            if (_shadekin.GetLightExposure(ent, ent.Comp.Threshold) >= ent.Comp.Threshold)
            {
                RemCompDeferred<ActiveEdgeSpreaderComponent>(ent);
                QueueDel(ent);
            }

            return;
        }

        // Its gona die anyway so we need to stop the spread!
        if (_shadekin.GetLightExposure(ent, ent.Comp.Threshold) >= ent.Comp.Threshold)
        {
            RemCompDeferred<ActiveEdgeSpreaderComponent>(ent);
            QueueDel(ent);
            return;
        }

        foreach (var neighbor in args.NeighborFreeTiles)
        {
            var coordinates = _map.GridTileToLocal(neighbor.Tile.GridUid, neighbor.Grid, neighbor.Tile.GridIndices);

            if (_shadekin.GetLightExposure(_transform.ToMapCoordinates(coordinates), ent.Comp.Threshold) >= ent.Comp.Threshold)
                continue;

            SpawnAtPosition(prototype.ID, coordinates);
            args.Updates--;

            if (args.Updates <= 0)
                return;
        }
    }
}
