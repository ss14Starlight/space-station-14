using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Shared._Starlight.IconSmoothing;
using Robust.Client.GameObjects;
using Robust.Shared.Map.Components;

namespace Content.Client.IconSmoothing;

public sealed partial class IconSmoothSystem
{
    [Dependency] private EntityQuery<LinearSmoothBlockComponent> _linearBlockQuery = default!;

    [Flags]
    private enum LinearConnections : byte
    {
        None = 0,
        Right = 1,
        Left = 2,
    }

    private enum LinearCorner : byte
    {
        None,
        Left,
        Right,
    }

    private void CalculateNewSpriteLinear(Entity<MapGridComponent>? gridEntity, IconSmoothComponent smooth,
        Entity<SpriteComponent> sprite, TransformComponent xform, EntityQuery<IconSmoothComponent> smoothQuery)
    {
        var connections = LinearConnections.None;
        var corner = LinearCorner.None;

        if (gridEntity is { } grid)
        {
            var pos = _mapSystem.TileIndicesFor(grid.Owner, grid.Comp, xform.Coordinates);
            var rotation = CardinalRotation(xform);

            var blocked = GetLinearBlock(sprite.Owner);

            if (smooth.LinearCorners)
                corner = GetLinearCorner(grid, sprite.Owner, smooth, pos, rotation, smoothQuery);

            if (corner == LinearCorner.None)
            {
                var right = RotatedOffset(rotation, new Vector2(1, 0));

                if ((blocked & LinearSmoothSide.Right) == 0
                    && LinearConnects(grid, smooth, pos, pos + right, rotation, smoothQuery))
                {
                    connections |= LinearConnections.Right;
                }

                if ((blocked & LinearSmoothSide.Left) == 0
                    && LinearConnects(grid, smooth, pos, pos - right, rotation, smoothQuery))
                {
                    connections |= LinearConnections.Left;
                }
            }
        }

        var key = corner switch
        {
            LinearCorner.Left => "corner_left",
            LinearCorner.Right => "corner_right",
            _ => ((int) connections).ToString(),
        };

        _sprite.LayerSetRsiState(sprite.AsNullable(), 0, ResolveLinearState(sprite, 0, smooth.StateBase, smooth.StateSuffix, key));

        foreach (var (layerKey, stateBase) in smooth.LinearLayers)
        {
            if (!_sprite.LayerMapTryGet(sprite.AsNullable(), layerKey, out var layer, false))
                continue;

            _sprite.LayerSetRsiState(sprite.AsNullable(), layer, ResolveLinearState(sprite, layer, stateBase, smooth.StateSuffix, key));
        }
    }

    private string ResolveLinearState(Entity<SpriteComponent> sprite, int layer, string stateBase, string suffix, string key)
    {
        string[] candidates =
        [
            $"{stateBase}{key}{suffix}",
            $"{stateBase}{key}",
            $"{stateBase}0{suffix}",
            $"{stateBase}0",
        ];

        if (_sprite.LayerGetEffectiveRsi(sprite.AsNullable(), layer) is not { } rsi)
            return candidates[0];

        foreach (var candidate in candidates)
        {
            if (rsi.TryGetState(candidate, out _))
                return candidate;
        }

        return candidates[^1];
    }

    private bool LinearConnects(Entity<MapGridComponent> grid, IconSmoothComponent smooth, Vector2i pos, Vector2i other,
        Angle rotation, EntityQuery<IconSmoothComponent> smoothQuery)
    {
        var candidates = _mapSystem.GetAnchoredEntities(grid.Owner, grid.Comp, other);
        while (candidates.MoveNext(out var entity))
        {
            if (!IsLinearMatch(smooth, entity.Value, smoothQuery, out var otherSmooth))
                continue;

            var otherRotation = CardinalRotation(Transform(entity.Value));
            if (otherRotation.EqualsApprox(rotation))
            {
                if (IsLinearSideBlocked(entity.Value, other, otherRotation, pos))
                    continue;

                return true;
            }

            if (smooth.LinearCorners
                && other + RotatedOffset(otherRotation, new Vector2(0, -1)) == pos
                && GetLinearCorner(grid, entity.Value, otherSmooth, other, otherRotation, smoothQuery) != LinearCorner.None)
            {
                return true;
            }
        }

        return false;
    }

    private LinearCorner GetLinearCorner(Entity<MapGridComponent> grid, EntityUid uid, IconSmoothComponent smooth,
        Vector2i pos, Angle rotation, EntityQuery<IconSmoothComponent> smoothQuery)
    {
        var blocked = GetLinearBlock(uid);
        var right = RotatedOffset(rotation, new Vector2(1, 0));
        var front = RotatedOffset(rotation, new Vector2(0, -1));
        var candidates = _mapSystem.GetAnchoredEntities(grid.Owner, grid.Comp, pos + front);
        while (candidates.MoveNext(out var entity))
        {
            if (!IsLinearMatch(smooth, entity.Value, smoothQuery, out _))
                continue;

            var sideRotation = CardinalRotation(Transform(entity.Value));
            var side = RotatedOffset(sideRotation, new Vector2(0, -1));
            if (side == front || side == -front)
                continue;

            var cornerSide = side == right ? LinearSmoothSide.Right : LinearSmoothSide.Left;
            var oppositeSide = cornerSide == LinearSmoothSide.Right ? LinearSmoothSide.Left : LinearSmoothSide.Right;

            if ((blocked & cornerSide) != 0)
                continue;

            if (IsLinearSideBlocked(entity.Value, pos + front, sideRotation, pos))
                continue;

            if ((blocked & oppositeSide) == 0
                && HasLinearPiece(grid, smooth, pos, pos - side, rotation, smoothQuery))
            {
                return LinearCorner.None;
            }

            return cornerSide == LinearSmoothSide.Right ? LinearCorner.Right : LinearCorner.Left;
        }

        return LinearCorner.None;
    }

    private bool HasLinearPiece(Entity<MapGridComponent> grid, IconSmoothComponent smooth, Vector2i from, Vector2i pos,
        Angle rotation, EntityQuery<IconSmoothComponent> smoothQuery)
    {
        var candidates = _mapSystem.GetAnchoredEntities(grid.Owner, grid.Comp, pos);
        while (candidates.MoveNext(out var entity))
        {
            if (IsLinearMatch(smooth, entity.Value, smoothQuery, out _)
                && CardinalRotation(Transform(entity.Value)).EqualsApprox(rotation)
                && !IsLinearSideBlocked(entity.Value, pos, rotation, from))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsLinearMatch(IconSmoothComponent smooth, EntityUid entity,
        EntityQuery<IconSmoothComponent> smoothQuery, [NotNullWhen(true)] out IconSmoothComponent? other)
        => smoothQuery.TryGetComponent(entity, out other)
            && other.SmoothKey != null
            && other.Enabled
            && (other.SmoothKey == smooth.SmoothKey || smooth.AdditionalKeys.Contains(other.SmoothKey));

    private LinearSmoothSide GetLinearBlock(EntityUid uid)
        => _linearBlockQuery.TryComp(uid, out var block) ? block.Blocked : LinearSmoothSide.None;

    private bool IsLinearSideBlocked(EntityUid uid, Vector2i pos, Angle rotation, Vector2i target)
    {
        var right = RotatedOffset(rotation, new Vector2(1, 0));
        var delta = target - pos;

        var side = delta == right ? LinearSmoothSide.Right
            : delta == -right ? LinearSmoothSide.Left
            : LinearSmoothSide.None;

        return (GetLinearBlock(uid) & side) != 0;
    }

    private static Angle CardinalRotation(TransformComponent xform)
        => xform.LocalRotation.GetCardinalDir().ToAngle();

    private static Vector2i RotatedOffset(Angle rotation, Vector2 offset)
    {
        var vec = rotation.RotateVec(offset);
        return new Vector2i((int) MathF.Round(vec.X), (int) MathF.Round(vec.Y));
    }
}
