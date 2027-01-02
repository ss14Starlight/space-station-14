using System.Numerics;
using Content.Shared.Coordinates;
using Content.Shared.EntityEffects;
using Content.Shared.EntityTable;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Random;

namespace Content.Shared._Starlight.EntityEffects.Effects.EntitySpawning;

/// <summary>
/// Spawns a number of entities from a given prototype at the coordinates of this entity.
/// Amount is modified by scale.
/// </summary>
/// <inheritdoc cref="EntityEffectSystem{T,TEffect}"/>
public sealed partial class SpawnEntityFromTableEntityEffectSystem : EntityEffectSystem<TransformComponent, SpawnEntityFromTable>
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private EntityTableSystem _entityTable = default!;
    [Dependency] private EntityManager _entityManager = default!;
    [Dependency] private IRobustRandom _robustRandom = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<SpawnEntityFromTable> args)
    {
        // The small addition keeps rounding errors from turning e.g. 2.9999998 into 2.
        var quantity = (int)MathF.Floor((args.Effect.Number * args.Scale) + 0.001f);
        var random = _robustRandom;

        if (_net.IsServer)
        {
            for (var i = 0; i < quantity; i++)
            {
                var spawns = _entityTable.GetSpawns(args.Effect.EntityTable, random);
                foreach (var proto in spawns)
                {
                    var randomOffset = new Vector2(random.NextFloat(-args.Effect.Offset, args.Effect.Offset), random.NextFloat(-args.Effect.Offset, args.Effect.Offset));
                    var ec = new EntityCoordinates(entity.Owner, entity.Owner.ToCoordinates().Position + randomOffset);
                    _entityManager.SpawnAtPosition(proto, ec);
                }
            }
        }
    }
}
