using System.Numerics;
using Content.Shared._Starlight.Medical.Cpr;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Containers;
using Robust.Shared.Enums;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.Medical.Cpr;

public sealed class CprOverlay : Robust.Client.Graphics.Overlay
{
    private const float SegmentWidth = 10f;
    private const float SegmentGap = 1f;
    private const float BarHeight = 4f;
    private const float BarWidth = SegmentWidth * 3f + SegmentGap * 2f;

    private static readonly Color[] _segmentColors =
    [
        new(0.9f, 0.15f, 0.15f),
        new(0.2f, 0.85f, 0.2f),
        new(1f, 0.55f, 0.1f)
    ];

    private readonly IEntityManager _entManager;
    private readonly IGameTiming _timing;
    private readonly SharedTransformSystem _transform;
    private readonly MetaDataSystem _meta;
    private readonly SharedContainerSystem _container;
    private readonly SpriteSystem _sprite;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    public CprOverlay(IEntityManager entManager, IGameTiming timing)
    {
        _entManager = entManager;
        _timing = timing;
        _transform = _entManager.EntitySysManager.GetEntitySystem<SharedTransformSystem>();
        _meta = _entManager.EntitySysManager.GetEntitySystem<MetaDataSystem>();
        _container = _entManager.EntitySysManager.GetEntitySystem<SharedContainerSystem>();
        _sprite = _entManager.System<SpriteSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var rotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;
        var rotationMatrix = Matrix3Helpers.CreateRotation(-rotation);
        var transformQuery = _entManager.GetEntityQuery<TransformComponent>();
        var metaQuery = _entManager.GetEntityQuery<MetaDataComponent>();
        var curTime = _timing.CurTime;
        var bounds = args.WorldAABB.Enlarged(5f);
        const int PixelsPerMeter = EyeManager.PixelsPerMeter;

        var enumerator = _entManager.AllEntityQueryEnumerator<
            CprTargetComponent,
            SpriteComponent,
            TransformComponent>();

        while (enumerator.MoveNext(out var uid, out var cpr, out var sprite, out var xform))
        {
            if (cpr.Performers.Count == 0 || xform.MapID != args.MapId)
                continue;

            var worldPosition = _transform.GetWorldPosition(xform, transformQuery);
            if (!bounds.Contains(worldPosition))
                continue;

            var meta = metaQuery.GetComponent(uid);
            if (_container.IsEntityOrParentInContainer(uid, meta, xform))
                continue;

            var time = meta.EntityPaused
                ? curTime - _meta.GetPauseTime(uid, meta)
                : curTime;
            var elapsed = Math.Max(0, (time - cpr.LastCompressionTime).TotalSeconds);
            var level = Math.Clamp(
                cpr.CompressionLevel - (float)elapsed * CprTargetComponent.CompressionDecayPerSecond,
                0f,
                CprTargetComponent.MaxCompressionLevel);

            var worldMatrix = Matrix3Helpers.CreateTranslation(worldPosition);
            handle.SetTransform(Matrix3x2.Multiply(rotationMatrix, worldMatrix));

            var spriteBounds = _sprite.GetLocalBounds((uid, sprite));
            var position = new Vector2(-BarWidth / 2f / PixelsPerMeter, spriteBounds.Height / 2f + 0.05f);

            for (var segment = 0; segment < _segmentColors.Length; segment++)
            {
                var segmentX = segment * (SegmentWidth + SegmentGap);
                var segmentBox = new Box2(
                    new Vector2(segmentX, 0f) / PixelsPerMeter,
                    new Vector2(segmentX + SegmentWidth, BarHeight) / PixelsPerMeter).Translated(position);
                handle.DrawRect(segmentBox, _segmentColors[segment].WithAlpha(0.35f));

                var fill = Math.Clamp(level - segment, 0f, 1f);
                if (fill <= 0f)
                    continue;

                var fillBox = new Box2(
                    new Vector2(segmentX, 0f) / PixelsPerMeter,
                    new Vector2(segmentX + SegmentWidth * fill, BarHeight) / PixelsPerMeter).Translated(position);
                handle.DrawRect(fillBox, _segmentColors[segment].WithAlpha(0.95f));
            }
        }

        handle.SetTransform(Matrix3x2.Identity);
    }
}
