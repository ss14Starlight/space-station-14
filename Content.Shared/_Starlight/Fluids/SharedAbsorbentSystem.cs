using System.Numerics;
using Content.Shared._Funkystation.Footprints;
using Content.Shared._Starlight.Explosion;
using Content.Shared.Chemistry.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Tag;
using Content.Shared.Timing;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Fluids;

public abstract partial class SharedAbsorbentSystem
{
    private static readonly Vector2i[] _plusCleaningOffsets =
    [
        Vector2i.Up,
        Vector2i.Down,
        Vector2i.Left,
        Vector2i.Right,
    ];

    private static readonly Vector2i[] _squareCornerCleaningOffsets =
    [
        Vector2i.UpLeft,
        Vector2i.UpRight,
        Vector2i.DownLeft,
        Vector2i.DownRight,
    ];

    private static readonly ProtoId<TagPrototype> SootWallTag = "Wall";
    private static readonly ProtoId<TagPrototype> SootWindowTag = "Window";

    private static readonly FixedPoint2 SootScrubCost = FixedPoint2.New(2);
    private const byte SootScrubCenter = 255;
    private const byte SootScrubAround = 160;

    [Dependency] private EntityQuery<FootprintComponent> _footprintQuery = default!;
    [Dependency] private SootSystem _soot = default!;
    [Dependency] private TagSystem _sootTags = default!;

    private readonly List<EntityUid> _footprintsToClean = [];

    private void CleanAdjacentFootprints(
        Entity<AbsorbentComponent, UseDelayComponent?> absorbEnt,
        Entity<SolutionComponent> absorberSoln,
        EntityUid user,
        EntityUid target)
    {
        var pattern = absorbEnt.Comp1.FootprintCleaning;
        if (pattern == FootprintCleaningPattern.Target)
            return;

        var xform = Transform(target);
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        _footprintsToClean.Clear();
        var tile = _mapSystem.CoordinatesToTile(gridUid, grid, xform.Coordinates);
        CollectFootprints(gridUid, grid, tile, _plusCleaningOffsets);

        if (pattern == FootprintCleaningPattern.Square)
            CollectFootprints(gridUid, grid, tile, _squareCornerCleaningOffsets);

        // Collect before cleaning because each successful clean converts the footprint into an anchored puddle.
        // Reuse the normal transfer path without repeating its sound, lunge, popup, or use-delay work.
        foreach (var footprint in _footprintsToClean)
            TryPuddleInteract(absorbEnt, absorberSoln, user, footprint, primaryInteraction: false);

        _footprintsToClean.Clear();
    }

    private void CollectFootprints(
        EntityUid gridUid,
        MapGridComponent grid,
        Vector2i origin,
        Vector2i[] offsets)
    {
        foreach (var offset in offsets)
        {
            var anchored = _mapSystem.GetAnchoredEntities(gridUid, grid, origin + offset);
            while (anchored.MoveNext(out var entity))
            {
                if (_footprintQuery.HasComponent(entity.Value))
                    _footprintsToClean.Add(entity.Value);
            }
        }
    }

    private bool TryScrubSoot(Entity<AbsorbentComponent> ent, EntityUid user, EntityUid? target, EntityCoordinates click)
    {
        if (target != null && !_sootTags.HasTag(target.Value, SootWallTag) && !_sootTags.HasTag(target.Value, SootWindowTag))
            return false;

        var coords = target != null ? Transform(target.Value).Coordinates : click;
        if (_transform.GetGrid(coords) is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return false;

        var tile = _mapSystem.CoordinatesToTile(gridUid, grid, coords);
        if (!_soot.HasSoot(gridUid, tile))
            return false;

        if (TryComp<UseDelayComponent>(ent, out var useDelay) && _useDelay.IsDelayed((ent.Owner, useDelay)))
            return true;

        if (ent.Comp.UseAbsorberSolution)
        {
            if (!SolutionContainer.TryGetSolution(ent.Owner, ent.Comp.SolutionName, out var soln))
                return false;

            var solution = soln.Value.Comp.Solution;
            var water = solution.GetTotalPrototypeQuantity(Puddle.GetAbsorbentReagents(solution));
            if (water < SootScrubCost)
            {
                _popups.PopupClient(Loc.GetString("mopping-system-no-water", ("used", ent)), ent, user);
                return true;
            }

            solution.SplitSolutionWithOnly(SootScrubCost, Puddle.GetAbsorbentReagents(solution));
            SolutionContainer.UpdateChemicals(soln.Value);
        }

        _soot.CleanTile(gridUid, tile, SootScrubCenter);
        var pattern = ent.Comp.FootprintCleaning;
        if (pattern != FootprintCleaningPattern.Target)
        {
            foreach (var offset in _plusCleaningOffsets)
                _soot.CleanTile(gridUid, tile + offset, SootScrubAround);
        }

        if (pattern == FootprintCleaningPattern.Square)
        {
            foreach (var offset in _squareCornerCleaningOffsets)
                _soot.CleanTile(gridUid, tile + offset, SootScrubAround);
        }

        _audio.PlayPredicted(ent.Comp.PickupSound, coords, user);
        if (useDelay != null)
            _useDelay.TryResetDelay((ent.Owner, useDelay));

        var userXform = Transform(user);
        var localPos = Vector2.Transform(_transform.ToMapCoordinates(coords).Position, _transform.GetInvWorldMatrix(userXform));
        localPos = userXform.LocalRotation.RotateVec(localPos);
        _melee.DoLunge(user, ent, Angle.Zero, localPos, null);
        return true;
    }
}
