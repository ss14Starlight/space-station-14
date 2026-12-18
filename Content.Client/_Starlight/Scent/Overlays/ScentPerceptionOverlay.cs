using Content.Client._Starlight.Computers.RemoteControl;
using Content.Client._Starlight.Scent.Systems;
using Content.Shared._Starlight.Scent.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;

namespace Content.Client._Starlight.Scent.Overlays;

// Renders scent markers per viewport so each smeller has independent visibility and fading.
public sealed partial class ScentPerceptionOverlay : Robust.Client.Graphics.Overlay
{
    [Dependency] private IEntityManager _entityManager = default!;

    private readonly RemoteControlInterface _remoteControl;
    private readonly ScentTrackingSystem _scentTracking;
    private readonly SpriteSystem _sprite;
    private readonly TransformSystem _transform;
    private readonly ContainerSystem _container;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    // Draw at 1 so that the scent overlay shows over BlindOverlay, DarkenedVisionOverlay, and BlurryVisionOverlay.
    public ScentPerceptionOverlay()
    {
        IoCManager.InjectDependencies(this);
        _remoteControl = _entityManager.System<RemoteControlInterface>();
        _scentTracking = _entityManager.System<ScentTrackingSystem>();
        _sprite = _entityManager.System<SpriteSystem>();
        _transform = _entityManager.System<TransformSystem>();
        _container = _entityManager.System<ContainerSystem>();
        ZIndex = 1;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (!_remoteControl.TryGetViewportEntity(args, out var viewer)
            || !_entityManager.TryGetComponent(viewer, out SmellerComponent? _))
            return false;

        return true;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (!_remoteControl.TryGetViewportEntity(args, out var viewer))
            return;

        var worldHandle = args.WorldHandle;
        var eyeRotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;

        var query = _entityManager.EntityQueryEnumerator<ScentMarkerComponent, SpriteComponent, TransformComponent, MetaDataComponent>();
        while (query.MoveNext(out var uid, out var marker, out var sprite, out var xform, out var meta))
        {
            if (xform.MapID != args.MapId)
                continue;

            if (!_scentTracking.IsMarkerVisibleTo(viewer, (uid, marker)))
                continue;

            if (_container.IsEntityInContainer(uid, meta))
                continue;

            var (position, rotation) = _transform.GetWorldPositionRotation(xform);

            if (!args.WorldBounds.Contains(position))
                continue;

            var color = _scentTracking.GetMarkerColorForViewer(viewer, (uid, marker));
            if (color.A <= 0f)
                continue;

            var oldColor = sprite.Color;
            try
            {
                _sprite.SetColor((uid, sprite), color);
                _sprite.RenderSprite((uid, sprite), worldHandle, eyeRotation, rotation, position);
            }
            finally
            {
                _sprite.SetColor((uid, sprite), oldColor);
            }
        }
    }
}
