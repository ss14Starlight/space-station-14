using Content.Server.Fluids.EntitySystems;
using Content.Server.Spreader;
using Content.Shared._Starlight.EntityEffects.Effects.Xenobiology;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Coordinates.Helpers;
using Content.Shared.EntityEffects;
using Content.Shared.Maps;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;

namespace Content.Server._Starlight.EntityEffects.Effects.Xenobiology;

/// <inheritdoc cref="SpreadSolution"/>
public sealed partial class SpreadSolutionEntityEffectSystem : EntityEffectSystem<TransformComponent, SpreadSolution>
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SmokeSystem _smoke = default!;
    [Dependency] private SpreaderSystem _spreader = default!;
    [Dependency] private TurfSystem _turf = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<SpreadSolution> args)
    {
        var effect = args.Effect;
        if (!_solutions.TryGetSolution(entity.Owner, effect.Solution, out _, out var solution))
            return;

        var mapCoords = _transform.GetMapCoordinates(entity);
        if (!_map.TryFindGridAt(mapCoords, out var gridUid, out var grid))
            return;

        var coords = _map.MapToGrid(gridUid, mapCoords);
        if (!_map.TryGetTileRef(gridUid, grid, coords, out var tile))
            return;

        if (_spreader.RequiresFloorToSpread(effect.Cloud.ToString()) && _turf.IsSpace(tile))
            return;

        // Split a copy, since other effects may still need the original.
        var contents = solution.Clone().SplitSolutionWithout(solution.Volume, effect.Excluded);
        var cloud = Spawn(effect.Cloud, coords.SnapToGrid());
        _smoke.StartSmoke(cloud, contents, effect.Duration, (int) MathF.Ceiling(effect.Tiles * args.Scale));
        _audio.PlayPvs(effect.Sound, coords, AudioParams.Default.WithVariation(0.25f));
    }
}
