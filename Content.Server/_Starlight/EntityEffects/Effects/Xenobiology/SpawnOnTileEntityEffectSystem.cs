using Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;
using Content.Shared.EntityEffects;
using Robust.Shared.Map.Components;

namespace Content.Server._Starlight.EntityEffects.Effects.Xenobiology;

/// <inheritdoc cref="SpawnOnTile"/>
public sealed partial class SpawnOnTileEntityEffectSystem : EntityEffectSystem<TransformComponent, SpawnOnTile>
{
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<SpawnOnTile> args)
    {
        if (!TryComp<MapGridComponent>(entity.Comp.GridUid, out var grid))
            return;

        var gridUid = entity.Comp.GridUid.Value;
        var tile = _map.TileIndicesFor(gridUid, grid, _transform.GetMapCoordinates(entity.Owner, entity.Comp));
        foreach (var anchored in _map.GetAnchoredEntities(gridUid, grid, tile))
        {
            if (Prototype(anchored)?.ID == args.Effect.Entity.Id)
                return;
        }

        Spawn(args.Effect.Entity, _map.GridTileToLocal(gridUid, grid, tile));
    }
}
