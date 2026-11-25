using System.Numerics;
using Content.Shared._Starlight.Explosion.Components;
using Content.Shared.Tag;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._Starlight.Explosion;

public abstract partial class SootOverlay : Robust.Client.Graphics.Overlay
{
    private static readonly ProtoId<ShaderPrototype> SootShader = "ExplosionSoot";
    private static readonly ProtoId<TagPrototype> WallTag = "Wall";
    private static readonly ProtoId<TagPrototype> WindowTag = "Window";
    private static readonly ProtoId<TagPrototype> DirectionalWindowTag = "DirectionalWindow";

    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private readonly bool _walls;
    private readonly SharedTransformSystem _xform;
    private readonly SharedMapSystem _map;
    private readonly TagSystem _tags;
    private readonly Dictionary<EntityUid, TileField> _fields = new();
    private readonly List<EntityUid> _stale = new();
    private List<Entity<MapGridComponent>> _grids = new();

    public override OverlaySpace Space => _walls ? OverlaySpace.WorldSpaceBelowFOV : OverlaySpace.WorldSpaceBelowEntities;

    protected SootOverlay(bool walls)
    {
        IoCManager.InjectDependencies(this);
        _walls = walls;
        _xform = _entMan.System<SharedTransformSystem>();
        _map = _entMan.System<SharedMapSystem>();
        _tags = _entMan.System<TagSystem>();

        ZIndex = walls ? -5 : 5;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var now = _timing.RealTime;

        _grids.Clear();
        _map.FindGridsIntersecting(args.MapId, args.WorldAABB, ref _grids);
        foreach (var grid in _grids)
        {
            if (!_entMan.TryGetComponent<SootGridComponent>(grid, out var soot) || soot.Tiles.Count == 0)
                continue;

            var matrix = _xform.GetWorldMatrix(grid);
            if (!Matrix3x2.Invert(matrix, out var inverse))
                continue;

            if (!_fields.TryGetValue(grid, out var field))
            {
                field = new TileField();
                _fields[grid] = field;
            }

            field.LastUsed = now;
            var tileSize = grid.Comp.TileSize;
            var local = inverse.TransformBox(args.WorldBounds);
            field.Begin(new Box2(local.BottomLeft / tileSize, local.TopRight / tileSize));

            var filled = Fill(grid, soot, field);
            if (!filled)
                continue;

            field.Shader ??= _proto.Index(SootShader).InstanceUnique();
            field.Shader.SetParameter("mode", _walls ? 1f : 0f);
            field.Upload(_clyde, matrix, tileSize, args.WorldBounds);

            handle.SetTransform(Matrix3x2.Identity);
            handle.UseShader(field.Shader);
            handle.DrawRect(args.WorldBounds, Color.White);
        }

        handle.UseShader(null);

        _stale.Clear();
        foreach (var (grid, field) in _fields)
        {
            if (now - field.LastUsed > TimeSpan.FromSeconds(10))
                _stale.Add(grid);
        }

        foreach (var grid in _stale)
        {
            _fields[grid].Dispose();
            _fields.Remove(grid);
        }
    }

    private bool Fill(Entity<MapGridComponent> grid, SootGridComponent soot, TileField field)
    {
        var any = false;
        var region = field.Region;

        // Small explosions on a big view are cheaper to walk by soot entries, big ones by visible tiles.
        if (soot.Tiles.Count <= region.Width * region.Height)
        {
            foreach (var (tile, amount) in soot.Tiles)
            {
                if (field.Contains(tile))
                    any |= FillTile(grid, tile, amount, field);
            }
        }
        else
        {
            for (var x = region.Left; x < region.Right; x++)
            {
                for (var y = region.Bottom; y < region.Top; y++)
                {
                    var tile = new Vector2i(x, y);
                    if (soot.Tiles.TryGetValue(tile, out var amount))
                        any |= FillTile(grid, tile, amount, field);
                }
            }
        }

        return any;
    }

    private bool FillTile(Entity<MapGridComponent> grid, Vector2i tile, byte amount, TileField field)
    {
        byte wall = 0;
        var anchored = _map.GetAnchoredEntitiesEnumerator(grid, grid.Comp, tile);
        while (anchored.MoveNext(out var ent))
        {
            if (_tags.HasTag(ent.Value, WallTag))
            {
                wall = 255;
                break;
            }

            if (_tags.HasTag(ent.Value, WindowTag) && !_tags.HasTag(ent.Value, DirectionalWindowTag))
                wall = 140;
        }

        var floor = _map.TryGetTileRef(grid, grid.Comp, tile, out var tileRef) && !tileRef.Tile.IsEmpty ? (byte) 255 : (byte) 0;
        field.Set(tile, new Rgba32(amount, floor, wall, 255));
        return _walls ? wall != 0 : floor != 0;
    }

    protected override void DisposeBehavior()
    {
        foreach (var field in _fields.Values)
        {
            field.Dispose();
        }

        _fields.Clear();
        base.DisposeBehavior();
    }
}

/// <summary>
/// Soot on floors, drawn under items and mobs.
/// </summary>
public sealed partial class FloorSootOverlay() : SootOverlay(false);

/// <summary>
/// Soot on walls and windows, drawn over them.
/// </summary>
public sealed partial class WallSootOverlay() : SootOverlay(true);
