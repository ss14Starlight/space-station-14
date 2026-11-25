using Content.Shared._Starlight.Explosion.Components;
using Content.Shared.Smoking;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Map.Components;

namespace Content.Client._Starlight.Explosion;

public sealed partial class SmokeCloudSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private SharedMapSystem _map = default!;

    private const float FadeIn = 0.5f;
    private const float FadeOut = 0.9f;

    public readonly Dictionary<EntityUid, Dictionary<Vector2i, Cell>> Grids = [];

    private readonly List<Vector2i> _toRemove = [];
    private readonly List<EntityUid> _gridsToRemove = [];

    public override void Initialize()
    {
        base.Initialize();
        _overlays.AddOverlay(new SmokeCloudOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlays.RemoveOverlay<SmokeCloudOverlay>();
        Grids.Clear();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        foreach (var cells in Grids.Values)
        {
            foreach (var cell in cells.Values)
            {
                cell.Target = 0f;
            }
        }

        var query = EntityQueryEnumerator<SmokeCloudComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var cloud, out var xform))
        {
            if (xform.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var gridComp))
                continue;

            var tile = _map.LocalToTile(grid, gridComp, xform.Coordinates);
            var color = cloud.Color;
            if (TryComp<AppearanceComponent>(uid, out var appearance)
                && _appearance.TryGetData<Color>(uid, SmokeVisuals.Color, out var reagentColor, appearance))
                color = reagentColor.WithAlpha(1f);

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

            cell.Target = MathF.Max(cell.Target, cloud.Density);
            cell.Color = color;
        }

        _gridsToRemove.Clear();
        foreach (var (grid, cells) in Grids)
        {
            _toRemove.Clear();
            foreach (var (tile, cell) in cells)
            {
                var rate = cell.Target > cell.Density ? FadeIn : FadeOut;
                cell.Density += (cell.Target - cell.Density) * (1f - MathF.Exp(-frameTime / rate));
                if (cell.Target <= 0f && cell.Density < 0.01f)
                    _toRemove.Add(tile);
            }

            foreach (var tile in _toRemove)
            {
                cells.Remove(tile);
            }

            if (cells.Count == 0)
                _gridsToRemove.Add(grid);
        }

        foreach (var grid in _gridsToRemove)
        {
            Grids.Remove(grid);
        }
    }

    public sealed class Cell
    {
        public float Density;
        public float Target;
        public Color Color;
    }
}
