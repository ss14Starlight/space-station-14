using Content.Client._Starlight.Accessibility;
using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._Starlight.Explosion;

public sealed partial class ExplosionFireOverlay : Robust.Client.Graphics.Overlay
{
    private static readonly ProtoId<ShaderPrototype> FireShader = "ExplosionFire";

    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private readonly ExplosionFireSystem _fire;
    private readonly SharedTransformSystem _xform;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    private const float ReducedFlashingHeat = 0.6f;

    public ExplosionFireOverlay()
    {
        IoCManager.InjectDependencies(this);
        _fire = _entMan.System<ExplosionFireSystem>();
        _xform = _entMan.System<SharedTransformSystem>();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
        => _fire.Blasts.Count > 0;

    protected override void Draw(in OverlayDrawArgs args)
    {
        var heatScale = _entMan.System<VisualSensitivitySystem>().ReducedFlashing ? ReducedFlashingHeat : 1f;
        var handle = args.WorldHandle;
        var now = _timing.CurTime;

        foreach (var blast in _fire.Blasts)
        {
            if (blast.Map != args.MapId)
                continue;

            Matrix3x2 matrix;
            float tileSize;
            if (blast.Grid is { } grid)
            {
                if (!_entMan.TryGetComponent<MapGridComponent>(grid, out var gridComp))
                    continue;

                matrix = _xform.GetWorldMatrix(grid);
                tileSize = gridComp.TileSize;
            }
            else
            {
                matrix = blast.SpaceMatrix;
                tileSize = blast.TileSize;
            }

            if (!Matrix3x2.Invert(matrix, out var inverse))
                continue;

            var local = inverse.TransformBox(args.WorldBounds);
            var field = blast.Field;
            field.Begin(new Box2(local.BottomLeft / tileSize, local.TopRight / tileSize));

            var since = (float) (now - blast.Start).TotalSeconds;
            var any = false;
            foreach (var (iteration, tiles) in blast.Tiles)
            {
                var (heat, smoke) = ExplosionFireSystem.Sample(blast, iteration, since);
                heat *= heatScale;
                if (heat < 0.004f && smoke < 0.004f)
                    continue;

                var value = new Rgba32((byte) (heat * 255f), (byte) (smoke * 255f), 0, 255);
                foreach (var tile in tiles)
                {
                    if (!field.Contains(tile))
                        continue;

                    field.Max(tile, value);
                    any = true;
                }
            }

            if (!any)
                continue;

            field.Shader ??= _proto.Index(FireShader).InstanceUnique();
            field.Shader.SetParameter("tint", blast.Tint ?? Vector3.One);
            field.Shader.SetParameter("tinted", blast.Tint != null ? 1f : 0f);
            field.Shader.SetParameter("coverSmoke", blast.SmokeUntilFinished ? 1f : 0f);
            field.Upload(_clyde, matrix, tileSize, args.WorldBounds);

            handle.SetTransform(Matrix3x2.Identity);
            handle.UseShader(field.Shader);
            handle.DrawRect(args.WorldBounds, Color.White);
        }

        handle.UseShader(null);
    }
}
