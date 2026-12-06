using System.Numerics;
using Content.Shared.Atmos.Components;
using Content.Shared._Starlight.VentCrawl.Components;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared.SubFloor;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;

namespace Content.Client._Starlight.VentCrawl;

public sealed partial class VentCrawPipeOverlay : Robust.Client.Graphics.Overlay
{
    [Dependency] private IEntityManager _entityManager = default!;

    private readonly RemoteControlInterface _remoteControl;
    private readonly SpriteSystem _spriteSystem;
    private readonly EntityLookupSystem _lookup;
    private readonly SharedTransformSystem _xformSys = default!;

    private static readonly Color _pipeGlowColor = new(0.4f, 0.8f, 1.0f, 0.35f);
    private static readonly Color _pipeBaseColor = new(0.75f, 0.92f, 1.0f, 1.0f);
    private static readonly Vector2[] _glowOffsets =
    {
        new(-GlowRadius, 0), new(GlowRadius, 0),
        new(0, -GlowRadius), new(0,  GlowRadius),
    };
    private const float GlowRadius = 0.015f;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public VentCrawPipeOverlay()
    {
        IoCManager.InjectDependencies(this);
        _remoteControl = _entityManager.System<RemoteControlInterface>();
        _spriteSystem = _entityManager.System<SpriteSystem>();
        _lookup = _entityManager.System<EntityLookupSystem>();
        _xformSys = _entityManager.System<SharedTransformSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (!_remoteControl.TryGetViewportEntity(args, out var viewer))
            return;

        if (!_entityManager.TryGetComponent<BeingVentCrawlComponent>(viewer, out var beingCrawl))
            return;

        if (!_entityManager.TryGetComponent<VentCrawlHolderComponent>(beingCrawl.Holder, out var holder))
            return;

        var playerLayer = ResolvePlayerLayer(holder);

        var worldHandle = args.WorldHandle;
        worldHandle.UseShader(null);

        if (!_entityManager.TryGetComponent<EyeComponent>(viewer, out var eye))
            return;

        var eyeRot = eye.Rotation;

        var query = _entityManager.EntityQueryEnumerator<
            PipeAppearanceComponent,
            SpriteComponent,
            TransformComponent>();

        while (query.MoveNext(out var uid, out _, out var sprite, out var xform))
        {
            if (xform.MapID != args.MapId)
                continue;

            var wasVisible = sprite.Visible;
            if (!wasVisible && !_entityManager.HasComponent<SubFloorHideComponent>(uid))
                continue;

            if (!_entityManager.HasComponent<VentCrawlManifoldComponent>(uid))
            {
                if (!_entityManager.TryGetComponent<AtmosPipeLayersComponent>(uid, out var pipeLayer))
                    continue;

                if (pipeLayer.CurrentPipeLayer != playerLayer)
                    continue;
            }

            var worldPos = _xformSys.GetWorldPosition(xform);

            if (!args.WorldBounds.Contains(worldPos))
                continue;

            var worldRot = _xformSys.GetWorldRotation(xform);

            var oldColor = sprite.Color;
            var oldLayerVisibility = new List<bool>();
            if (!wasVisible)
            {
                // Subfloor visibility is global; reveal these layers only while drawing this viewport.
                foreach (var layer in sprite.AllLayers)
                {
                    oldLayerVisibility.Add(layer.Visible);
                    layer.Visible = true;
                }
            }

            try
            {
                _spriteSystem.SetColor((uid, sprite), _pipeGlowColor);

                foreach (var offset in _glowOffsets)
                {
                    _spriteSystem.RenderSprite(
                        (uid, sprite),
                        args.WorldHandle,
                        eyeRot,
                        worldRot,
                        worldPos + offset);
                }

                _spriteSystem.SetColor((uid, sprite), _pipeBaseColor);

                _spriteSystem.RenderSprite(
                    (uid, sprite),
                    args.WorldHandle,
                    eyeRot,
                    worldRot,
                    worldPos);
            }
            finally
            {
                _spriteSystem.SetColor((uid, sprite), oldColor);

                if (!wasVisible)
                {
                    var layerIndex = 0;
                    foreach (var layer in sprite.AllLayers)
                        layer.Visible = oldLayerVisibility[layerIndex++];
                }
            }
        }
    }

    private AtmosPipeLayer ResolvePlayerLayer(VentCrawlHolderComponent holder)
    {
        if (holder.CurrentTube != null
            && _entityManager.HasComponent<VentCrawlManifoldComponent>(holder.CurrentTube.Value)
            && holder.ManifoldLayer != null)
            return holder.ManifoldLayer.Value;

        if (holder.CurrentTube != null
            && _entityManager.TryGetComponent<AtmosPipeLayersComponent>(holder.CurrentTube.Value, out var cur))
            return cur.CurrentPipeLayer;

        if (holder.NextTube != null
            && _entityManager.TryGetComponent<AtmosPipeLayersComponent>(holder.NextTube.Value, out var next))
            return next.CurrentPipeLayer;

        return AtmosPipeLayer.Primary;
    }
}
