using System.Numerics;
using Content.Client._Starlight.Computers.RemoteControl;
using Content.Shared._Starlight.Snapshots;
using Content.Shared.Hands.EntitySystems;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Map;

namespace Content.Client._Starlight.Snapshots;

/// <summary>
/// While the local player looks through a viewfinder, frames the area a snapshot taken at the mouse would cover.
/// Everything outside the frame is dimmed, and the frame turns red when the spot is out of range.
/// </summary>
public sealed partial class SnapshotCaptureViewfinderOverlay : Robust.Client.Graphics.Overlay
{
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IEyeManager _eye = default!;

    private readonly SharedHandsSystem _hands;
    private readonly SharedTransformSystem _transform;
    private readonly ClientSnapshotCaptureSystem _capture;
    private readonly RemoteControlInterface _remoteControl;
    private readonly EntityQuery<SnapshotCaptureComponent> _captureQuery;

    private static readonly Color _frameColor = Color.White.WithAlpha(0.9f);
    private static readonly Color _outOfRangeColor = Color.Red.WithAlpha(0.9f);
    private static readonly Color _dimColor = Color.Black.WithAlpha(0.35f);

    /// <summary>
    /// Viewfinder drawing sizes, in tiles.
    /// </summary>
    private const float LineWidth = 0.06f;
    private const float CornerLength = 1f;
    private const float CrosshairLength = 0.25f;

    /// <summary>
    /// How far the dimming reaches past the frame, in tiles.
    /// </summary>
    private const float DimReach = 64f;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public SnapshotCaptureViewfinderOverlay()
    {
        IoCManager.InjectDependencies(this);
        _hands = _entityManager.System<SharedHandsSystem>();
        _transform = _entityManager.System<SharedTransformSystem>();
        _capture = _entityManager.System<ClientSnapshotCaptureSystem>();
        _remoteControl = _entityManager.System<RemoteControlInterface>();
        _captureQuery = _entityManager.GetEntityQuery<SnapshotCaptureComponent>();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
        => TryGetAimedCapture(args, out _, out _);

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (!TryGetAimedCapture(args, out var player, out var capture))
            return;

        var mouseScreen = _input.MouseScreenPosition;
        var playerPos = _transform.GetMapCoordinates(player);
        var mouse = _eye.PixelToMap(mouseScreen);
        if (mouse.MapId != args.MapId)
            return;

        // Same clamping the shot uses, so the frame is where the snapshot will be.
        var center = _capture.ClampToScreen(mouse, capture.Comp.HalfExtents, out var frame);
        var inRange = playerPos.MapId == center.MapId
            && (center.Position - playerPos.Position).Length() <= capture.Comp.MaxRange;

        var color = inRange ? _frameColor : _outOfRangeColor;

        var box = frame.Box;
        var handle = args.WorldHandle;
        handle.SetTransform(frame.FrameToWorld);

        // Dim around the frame, like the edge of a viewfinder.
        handle.DrawRect(new Box2(box.Left - DimReach, box.Top, box.Right + DimReach, box.Top + DimReach), _dimColor);
        handle.DrawRect(new Box2(box.Left - DimReach, box.Bottom - DimReach, box.Right + DimReach, box.Bottom), _dimColor);
        handle.DrawRect(new Box2(box.Left - DimReach, box.Bottom, box.Left, box.Top), _dimColor);
        handle.DrawRect(new Box2(box.Right, box.Bottom, box.Right + DimReach, box.Top), _dimColor);

        handle.DrawRect(box, color.WithAlpha(0.3f), filled: false);
        DrawCorner(handle, box.BottomLeft, new Vector2(1, 1), color);
        DrawCorner(handle, box.BottomRight, new Vector2(-1, 1), color);
        DrawCorner(handle, box.TopLeft, new Vector2(1, -1), color);
        DrawCorner(handle, box.TopRight, new Vector2(-1, -1), color);

        var middle = frame.CenterTile + new Vector2(0.5f);
        handle.DrawRect(Box2.CenteredAround(middle, new Vector2(CrosshairLength * 2, LineWidth)), color);
        handle.DrawRect(Box2.CenteredAround(middle, new Vector2(LineWidth, CrosshairLength * 2)), color);

        handle.SetTransform(Matrix3x2.Identity);
    }

    private bool TryGetAimedCapture(
        in OverlayDrawArgs args,
        out EntityUid player,
        out Entity<SnapshotCaptureComponent> capture)
    {
        player = default;
        capture = default;

        if (!_remoteControl.TryGetViewportEntity(args, out player)
            || player != _player.LocalEntity
            || _hands.GetActiveItem(player) is not { } item
            || !_captureQuery.TryComp(item, out var captureComponent)
            || !captureComponent.Aiming)
        {
            return false;
        }

        capture = (item, captureComponent);
        return true;
    }

    /// <summary>
    /// Draws an L-shaped bracket at a frame corner.
    /// </summary>
    private static void DrawCorner(DrawingHandleWorld handle, Vector2 corner, Vector2 inward, Color color)
    {
        var horizontalEnd = corner + new Vector2(inward.X * CornerLength, inward.Y * LineWidth);
        var verticalEnd = corner + new Vector2(inward.X * LineWidth, inward.Y * CornerLength);
        handle.DrawRect(Box2.FromTwoPoints(corner, horizontalEnd), color);
        handle.DrawRect(Box2.FromTwoPoints(corner, verticalEnd), color);
    }
}
