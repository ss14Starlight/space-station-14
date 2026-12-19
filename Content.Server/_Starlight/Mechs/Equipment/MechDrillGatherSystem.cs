using Content.Server.Gatherable;
using Content.Server.Gatherable.Components;
using Content.Shared._Starlight.Mechs;
using Content.Shared.Damage.Systems;
using Content.Shared.Mining.Components;
using Robust.Shared.Map.Components;

namespace Content.Server._Starlight.Mechs.Equipment;

public sealed partial class MechDrillGatherSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private GatherableSystem _gatherable = default!;
    [Dependency] private SharedMapSystem _map = default!;

    private readonly List<EntityUid> _toMine = [];

    [SubscribeLocalEvent]
    private void OnGatherableHit(Entity<GatherableComponent> ent, ref MechDrillHitEvent args)
        => MineAround(ent, ref args);

    [SubscribeLocalEvent]
    private void OnRockHit(Entity<MiningScannerViewableComponent> ent, ref MechDrillHitEvent args)
        => MineAround(ent, ref args);

    [SubscribeLocalEvent]
    private void OnGatherableCanMine(Entity<GatherableComponent> ent, ref MechDrillCanMineEvent args)
        => args.CanMine = true;

    [SubscribeLocalEvent]
    private void OnRockCanMine(Entity<MiningScannerViewableComponent> ent, ref MechDrillCanMineEvent args)
        => args.CanMine = true;

    private void MineAround(EntityUid target, ref MechDrillHitEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        _toMine.Clear();
        _toMine.Add(target);

        var xform = Transform(target);
        if (args.MineRadius > 0 &&
            xform.Anchored &&
            xform.GridUid is { } gridUid &&
            TryComp<MapGridComponent>(gridUid, out var grid))
        {
            var center = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
            for (var x = -args.MineRadius; x <= args.MineRadius; x++)
            {
                for (var y = -args.MineRadius; y <= args.MineRadius; y++)
                {
                    var anchored = _map.GetAnchoredEntities(gridUid, grid, center + new Vector2i(x, y));
                    while (anchored.MoveNext(out var uid))
                    {
                        if (uid != target && IsRock(uid.Value))
                            _toMine.Add(uid.Value);
                    }
                }
            }
        }

        foreach (var uid in _toMine)
        {
            if (TerminatingOrDeleted(uid))
                continue;

            if (HasComp<GatherableComponent>(uid))
                _gatherable.Gather(uid, args.Mech);
            else if (args.RockDamage != null)
                _damageable.TryChangeDamage(uid, args.RockDamage, ignoreResistances: true, origin: args.Mech);
        }
    }

    private bool IsRock(EntityUid uid)
        => HasComp<GatherableComponent>(uid) || HasComp<MiningScannerViewableComponent>(uid);
}
