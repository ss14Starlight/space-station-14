using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._Starlight.Explosion;

public sealed partial class SmokeCloudOverlay : Robust.Client.Graphics.Overlay
{
    private static readonly ProtoId<ShaderPrototype> CloudShader = "SmokeCloud";

    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private readonly SmokeCloudSystem _smoke;
    private readonly SharedTransformSystem _xform;
    private readonly Dictionary<EntityUid, TileField> _fields = new();
    private readonly List<EntityUid> _stale = new();

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    public SmokeCloudOverlay()
    {
        IoCManager.InjectDependencies(this);
        _smoke = _entMan.System<SmokeCloudSystem>();
        _xform = _entMan.System<SharedTransformSystem>();
.
        ZIndex = 10;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return _smoke.Grids.Count > 0 || _fields.Count > 0;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var now = _timing.RealTime;
        var eye = args.Viewport.Eye?.Position.Position ?? args.WorldBounds.Center;
        var blockSight = args.Viewport.Eye?.DrawFov ?? true;

        foreach (var (grid, cells) in _smoke.Grids)
        {
            if (!_entMan.TryGetComponent<MapGridComponent>(grid, out var gridComp)
                || !_entMan.TryGetComponent<TransformComponent>(grid, out var gridXform)
                || gridXform.MapID != args.MapId)
            {
                continue;
            }

            var matrix = _xform.GetWorldMatrix(gridXform);
            if (!Matrix3x2.Invert(matrix, out var inverse))
                continue;

            if (!_fields.TryGetValue(grid, out var field))
            {
                field = new TileField();
                _fields[grid] = field;
            }

            field.LastUsed = now;
            var tileSize = gridComp.TileSize;
            var local = inverse.TransformBox(args.WorldBounds);
            field.Begin(new Box2(local.BottomLeft / tileSize, local.TopRight / tileSize));

            var any = false;
            foreach (var (tile, cell) in cells)
            {
                if (cell.Density < 0.004f || !field.Contains(tile))
                    continue;

                var density = Math.Clamp(cell.Density, 0f, 1f);
                field.Set(tile, new Rgba32(cell.Color.R * density, cell.Color.G * density, cell.Color.B * density, density));
                any = true;
            }

            if (!any)
                continue;

            field.Shader ??= _proto.Index(CloudShader).InstanceUnique();
            field.Shader.SetParameter("eyeWorld", eye);
            field.Shader.SetParameter("blockSight", blockSight ? 1f : 0f);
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
