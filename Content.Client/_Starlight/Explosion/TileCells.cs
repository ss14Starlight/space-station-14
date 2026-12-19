using Content.Shared.Smoking;
using Robust.Client.GameObjects;
using Robust.Shared.Map.Components;

namespace Content.Client._Starlight.Explosion;

public sealed class TileCells(float fadeIn, float fadeOut)
{
    public readonly Dictionary<EntityUid, Dictionary<Vector2i, Cell>> Grids = [];

    private readonly List<Vector2i> _toRemove = [];
    private readonly List<EntityUid> _gridsToRemove = [];

    /// <summary>
    /// Clears every tile's target so only tiles marked this frame stay visible.
    /// </summary>
    public void BeginFrame()
    {
        foreach (var cells in Grids.Values)
            foreach (var cell in cells.Values)
                cell.Target = 0f;
    }

    /// <summary>
    /// Marks the tile under an entity. Chemical effects take the colour of their reagents.
    /// </summary>
    public void Mark(IEntityManager entMan, AppearanceSystem appearance, SharedMapSystem map,
        EntityUid uid, TransformComponent xform, float density, Color color)
    {
        if (xform.GridUid is not { } grid || !entMan.TryGetComponent<MapGridComponent>(grid, out var gridComp))
            return;

        if (entMan.TryGetComponent<AppearanceComponent>(uid, out var appearanceComp)
            && appearance.TryGetData<Color>(uid, SmokeVisuals.Color, out var reagentColor, appearanceComp))
            color = reagentColor.WithAlpha(1f);

        var tile = map.LocalToTile(grid, gridComp, xform.Coordinates);
        if (!Grids.TryGetValue(grid, out var cells))
        {
            cells = new Dictionary<Vector2i, Cell>();
            Grids[grid] = cells;
        }

        if (!cells.TryGetValue(tile, out var cell))
        {
            cell = new Cell { Color = color };
            cells[tile] = cell;
        }

        cell.Target = MathF.Max(cell.Target, density);
        cell.Color = color;
    }

    /// <summary>
    /// Moves every tile toward its target and drops tiles that have faded out.
    /// </summary>
    public void Step(float frameTime)
    {
        _gridsToRemove.Clear();
        foreach (var (grid, cells) in Grids)
        {
            _toRemove.Clear();
            foreach (var (tile, cell) in cells)
            {
                var rate = cell.Target > cell.Density ? fadeIn : fadeOut;
                cell.Density += (cell.Target - cell.Density) * (1f - MathF.Exp(-frameTime / rate));
                if (cell.Target <= 0f && cell.Density < 0.01f)
                    _toRemove.Add(tile);
            }

            foreach (var tile in _toRemove)
                cells.Remove(tile);

            if (cells.Count == 0)
                _gridsToRemove.Add(grid);
        }

        foreach (var grid in _gridsToRemove)
            Grids.Remove(grid);
    }

    public void Clear()
        => Grids.Clear();

    public sealed class Cell
    {
        public float Density;
        public float Target;
        public Color Color;
    }
}
